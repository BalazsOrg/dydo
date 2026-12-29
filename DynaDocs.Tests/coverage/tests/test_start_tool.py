"""lint/start-tool.sh, the release's start of what it is about to publish, with stand-ins for `dotnet` and for dydo."""
import io
import os
import platform
import shutil
import subprocess
import tarfile
import tempfile
import unittest
import zipfile
from pathlib import Path

from test_update_tool import DENY, answer
from workflow_fixtures import ROOT

# Like the real one, `init` adds its completion to the user's profile, unless the shell is unknown.
DYDO = """#!/bin/sh
{first}
[ "$1" != init ] || [ "$SHELL" = none ] || echo completions >> "$PROFILE"
[ "$1" != guard ] || cat > /dev/null
[ "$1" != "{fails}" ] || exit 1
[ "$1" != guard ] || printf '%s' '{said}'
"""
# Installs the dydo it finds in the folder, as a link; `dotnet <dll> ...` runs the dll, which warns on the old .NET.
DOTNET = """#!/bin/sh
if [ "$1" = tool ]; then mkdir -p "$5" && ln -s "$7/native" "$5/dydo"; exit; fi
dll="$1"; shift
case "$0" in *10.0.11*) {old} ;; esac
sh "$dll" "$@"
"""
WARNS = "echo 'WARNING: old' >&2"
SETTINGS = """{
  "runtimeOptions": {
    "tfm": "net10.0",
    "rollForward": "LatestMinor",
    "framework": {
      "name": "Microsoft.NETCore.App",
      "version": "10.0.0"
    }
  }
}"""
MANAGED = ("any", "linux-musl-x64", "linux-musl-arm64")


def dydo(said=DENY, fails="", first=""):
    return DYDO.format(said=said, fails=fails, first=first).encode()


@unittest.skipUnless(platform.system() == "Linux", "the stand-ins are for the script's Linux part")
class StartToolTests(unittest.TestCase):
    def start(self, changed=None, program=None, old=WARNS, runtimes=("10.0.16", "10.0.11"), settings=SETTINGS, system=None):
        """The script on a folder whose parts all work, but for `changed`, which holds `program` instead."""
        parts = {part: program if part == changed else dydo() for part in ("installed", "archive", *MANAGED)}
        folder = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, folder)
        packages, root = folder / "packages", folder / "dotnet"
        for path in (packages, root / "host", *(root / "shared/Microsoft.NETCore.App" / version for version in runtimes)):
            path.mkdir(parents=True)
        self.profile = folder / "home/.bashrc"
        self.profile.parent.mkdir()
        self.profile.write_text("mine\n", encoding="utf-8")
        tools = [(root / "dotnet", DOTNET.format(old=old).encode()), (packages / "native", parts["installed"])]
        if system:
            tools.append((root / "uname", f"#!/bin/sh\necho {system}\n".encode()))
        for path, text in tools:
            path.write_bytes(text)
            path.chmod(0o755)
        for part in MANAGED:
            with zipfile.ZipFile(packages / f"dydo.{part}.1.0.0.nupkg", "w") as package:
                package.writestr(f"tools/net10.0/{part}/dydo.dll", parts[part])
                package.writestr(f"tools/net10.0/{part}/dydo.runtimeconfig.json", settings if part == "linux-musl-x64" else SETTINGS)
        with tarfile.open(packages / "dydo-linux-x64.tar.gz", "w:gz") as archive:
            entry = tarfile.TarInfo("./dydo")
            entry.size, entry.mode = len(parts["archive"]), 0o755
            archive.addfile(entry, io.BytesIO(parts["archive"]))
        return subprocess.run(["bash", str(ROOT / "lint/start-tool.sh"), str(packages), str(packages / "dydo-linux-x64.tar.gz")],
                              capture_output=True, text=True, check=False,
                              env={"PATH": f"{root}:{os.environ['PATH']}", "DOTNET_ROOT": str(root), "HOME": str(self.profile.parent),
                                   "PROFILE": str(self.profile), "SHELL": "/bin/bash"})

    def test_every_package_and_the_archive_must_work_before_anything_is_published(self):
        """Job: contract: DYD-4948, what is published has been started; `init all` and `check` load what a guard call does not."""
        done = self.start()
        self.assertEqual(0, done.returncode, done.stderr)
        self.assertEqual(8, done.stdout.count(" starts, and its guard refuses"), done.stdout)
        self.assertEqual("mine\n", self.profile.read_text(encoding="utf-8"))
        for part, named in (("installed", "the dydo that dotnet tool installs"), ("archive", "dydo-linux-x64.tar.gz"),
                            *((part, f"dydo.{part} on .NET") for part in MANAGED)):
            for case, program in (("it is empty", b""), ("its guard allows the call", dydo(answer("allow"))),
                                  *((f"{command} fails", dydo(fails=command)) for command in ("version", "guard", "init", "check"))):
                with self.subTest(part=part, case=case):
                    done = self.start(part, program)
                    self.assertEqual(1, done.returncode, done.stdout)
                    self.assertIn(f"start-tool: {named}", done.stderr)
                    self.assertIn("does not work", done.stderr)

    def test_a_deny_the_hosts_do_not_take_is_no_refusal(self):
        """Job: trap: DYD-5174, any output with the fragment "permissionDecision":"deny" passed for a refusal, also one the hosts do not take."""
        for case, said in (("two answers", DENY + DENY), ("a field more", DENY[:-1] + ', "debug": 1}'), ("no reason", answer(permissionDecisionReason=""))):
            with self.subTest(case=case):
                done = self.start("installed", dydo(said))
                self.assertEqual(1, done.returncode, done.stdout)
                self.assertIn("start-tool: the dydo that dotnet tool installs does not work", done.stderr)

    def test_the_profiles_of_whoever_runs_it_stay_as_they_were(self):
        """Job: trap: DYD-5174, dydo init could add its completion to the runner's own profile."""
        done = self.start("archive", dydo(first='echo changed >> "$PROFILE"'))
        self.assertEqual(1, done.returncode, done.stdout)
        self.assertIn("start-tool: a shell profile outside this check's own folder was changed", done.stderr)
        done = self.start(system="MINGW64_NT-10.0")
        self.assertEqual(1, done.returncode, done.stdout)
        self.assertIn("start-tool.sh: on Windows this writes to your own profile, so it runs only on a GitHub runner", done.stderr)

    def test_dydo_warns_on_the_old_runtime_and_on_no_other(self):
        """Job: contract: DYD-4953, on a runtime dydo takes for an old one its network commands refuse."""
        for named, done in (("the dydo that dotnet tool installs", self.start("installed", dydo(first=WARNS))),
                            ("dydo.any on .NET 10.0.16", self.start("any", dydo(first=WARNS))),
                            ("dydo.any on .NET 10.0.11", self.start(old=":"))):
            with self.subTest(named=named):
                self.assertEqual(1, done.returncode, done.stdout)
                self.assertIn(f"start-tool: {named} does not work", done.stderr)

    def test_a_package_must_ask_for_every_dotnet_10(self):
        """Job: trap: DYD-5097, a package that asks for 10.0.11 started here, and its guard did not start on 10.0.0."""
        for case, old, new in (("a later runtime", '"10.0.0"', '"10.0.11"'), ("no later one", "LatestMinor", "Disable"),
                               ("the web runtime", "Microsoft.NETCore.App", "Microsoft.AspNetCore.App")):
            with self.subTest(case=case):
                done = self.start(settings=SETTINGS.replace(old, new))
                self.assertEqual(1, done.returncode, done.stdout)
                self.assertIn("start-tool: dydo.linux-musl-x64 does not ask .NET for 10.0.0", done.stderr)

    def test_a_machine_without_an_old_runtime_proves_nothing(self):
        """Job: trap: the start on an old .NET must not drop out unseen when the SDK stops bringing one."""
        done = self.start(runtimes=("10.0.16",))
        self.assertEqual(1, done.returncode, done.stdout)
        self.assertIn("no .NET 10 older than", done.stderr)


if __name__ == "__main__":
    unittest.main()
