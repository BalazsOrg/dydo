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

from workflow_fixtures import ROOT

DYDO = """#!/bin/sh
[ "$1" != guard ] || cat > /dev/null
[ "$1" != "{fails}" ] || exit 1
[ "$1" != guard ] || echo '{{"permissionDecision":"{answer}"}}'
"""
# Installs the dydo it finds in the folder, as a link; `dotnet --roll-forward Disable <dll> ...` runs the dll.
DOTNET = """#!/bin/sh
if [ "$1" = tool ]; then mkdir -p "$5" && ln -s "$7/native" "$5/dydo"; else shift 2; dll="$1"; shift; sh "$dll" "$@"; fi
"""
MANAGED = ("any", "linux-musl-x64", "linux-musl-arm64")


def dydo(answer="deny", fails=""):
    return DYDO.format(answer=answer, fails=fails).encode()


@unittest.skipUnless(platform.system() == "Linux", "the stand-ins are for the script's Linux part")
class StartToolTests(unittest.TestCase):
    def start(self, changed=None, program=None):
        """The script on a folder whose parts all work, but for `changed`, which holds `program` instead."""
        parts = {part: program if part == changed else dydo() for part in ("installed", "archive", *MANAGED)}
        folder = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, folder)
        packages, root = folder / "packages", folder / "dotnet"
        for path in (packages, root / "host", root / "shared/Microsoft.NETCore.App"):
            path.mkdir(parents=True)
        for path, text in ((root / "dotnet", DOTNET.encode()), (packages / "native", parts["installed"])):
            path.write_bytes(text)
            path.chmod(0o755)
        for part in MANAGED:
            with zipfile.ZipFile(packages / f"dydo.{part}.1.0.0.nupkg", "w") as package:
                package.writestr(f"tools/net10.0/{part}/dydo.dll", parts[part])
        with tarfile.open(packages / "dydo-linux-x64.tar.gz", "w:gz") as archive:
            entry = tarfile.TarInfo("./dydo")
            entry.size, entry.mode = len(parts["archive"]), 0o755
            archive.addfile(entry, io.BytesIO(parts["archive"]))
        return subprocess.run(["bash", str(ROOT / "lint/start-tool.sh"), str(packages), str(packages / "dydo-linux-x64.tar.gz")],
                              capture_output=True, text=True, check=False, env={"PATH": f"{root}:{os.environ['PATH']}", "DOTNET_ROOT": str(root)})

    def test_every_package_and_the_archive_must_work_before_anything_is_published(self):
        """Job: contract: DYD-4948, what is published has been started; `init all` and `check` load what a guard call does not."""
        done = self.start()
        self.assertEqual(0, done.returncode, done.stderr)
        self.assertEqual(5, done.stdout.count(" starts, and its guard refuses"), done.stdout)
        for part, named in (("installed", "the dydo that dotnet tool installs"), ("archive", "dydo-linux-x64.tar.gz"),
                            *((part, f"dydo.{part} on .NET") for part in MANAGED)):
            for case, program in (("it is empty", b""), ("its guard allows the call", dydo(answer="allow")),
                                  *((f"{command} fails", dydo(fails=command)) for command in ("version", "guard", "init", "check"))):
                with self.subTest(part=part, case=case):
                    done = self.start(part, program)
                    self.assertEqual(1, done.returncode, done.stdout)
                    self.assertIn(f"start-tool: {named}", done.stderr)
                    self.assertIn("does not work", done.stderr)


if __name__ == "__main__":
    unittest.main()
