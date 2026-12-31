"""verify-dydo's driver, control_dydo.py, at its command line: what cleanup and doctor leave on disk.

verify_dydo_fixture.py lays a run out the way `launch` allocates one; no case builds a candidate.

Spec: skills/engineering/verify-dydo/SKILL.md, Doctor and Cleanup, and its launch paragraph
("Unconfirmed process cleanup retains scratch"; "A linked path causes refusal, not recursive
deletion"). Windows is not tested (Balazs, 16 Dec)."""
import json
import os
from pathlib import Path
import sys
import unittest

from verify_dydo_fixture import DriverCheckout


@unittest.skipUnless(sys.platform == "linux", "the driver's POSIX owner; Windows is not tested (16 Dec ruling)")
class VerifyDydoDriverTests(DriverCheckout, unittest.TestCase):
    def test_cleanup_deletes_only_scratch_records_it_and_repeats(self):
        """Job: contract: verify-dydo SKILL.md Cleanup, deletes only RUN/scratch, records that scratch is absent, keeps evidence, is repeatable and works after a failed launch"""
        first = self.driver("cleanup", self.run_path)
        second = self.driver("cleanup", self.run_path)

        self.assertEqual((0, 0), (first.returncode, second.returncode), first.stderr + second.stderr)
        self.assertFalse((self.run_path / "scratch").exists())
        self.assertEqual("{}", (self.run_path / "evidence/candidate.json").read_text())
        self.assertEqual({"scratch_absent": True}, json.loads((self.run_path / "evidence/cleanup.json").read_text()))
        self.assertEqual({"evidence", "owner.json", "state.json"}, {path.name for path in self.run_path.iterdir()})

    def test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing(self):
        """Job: trap: verify-dydo SKILL.md Cleanup, validates the exact run and its tree before deleting; a linked path is refused, not followed"""
        foreign = self.fixture.scratch / "foreign"
        foreign.mkdir()
        (foreign / "keep.txt").write_text("foreign")
        linked = self.allocate("1" * 32)
        os.symlink(foreign, linked / "scratch/project/escape", target_is_directory=True)
        cases = {"scratch links outside the run": linked,
                 "owner names another checkout": self.allocate("2" * 32, checkout=self.fixture.scratch / "other"),
                 "run lies outside the driver's runs": self.allocate("3" * 32, parent=self.fixture.scratch / "loose"),
                 "run name is not a run id": self.allocate("not-a-run-id")}
        for name, run in cases.items():
            with self.subTest(name):
                outcome = self.driver("cleanup", run)

                self.assertNotEqual(0, outcome.returncode)
                self.assertEqual("scratch", (run / "scratch/project/file.txt").read_text())
                self.assertEqual("foreign", (foreign / "keep.txt").read_text())
                self.assertFalse((run / "evidence/cleanup.json").exists())

    def test_unconfirmed_process_cleanup_retains_scratch_for_inspection(self):
        """Job: contract: verify-dydo SKILL.md launch, unconfirmed process cleanup retains scratch for inspection"""
        receipt = self.run_path / "evidence/cli-1"
        receipt.mkdir()
        (receipt / "result.json").write_text(json.dumps({"cleanup_confirmed": False}))

        outcome = self.driver("cleanup", self.run_path)

        self.assertNotEqual(0, outcome.returncode)
        self.assertTrue((self.run_path / "scratch/project/file.txt").exists())
        self.assertFalse((self.run_path / "evidence/cleanup.json").exists())

    def test_doctor_on_the_unchanged_candidate_runs_its_version_and_passes(self):
        """Job: contract: verify-dydo SKILL.md Doctor, the must-allow twin: an unchanged run passes every check, runs the candidate's actual --version and exits 0"""
        self.ready()

        outcome = self.driver("doctor", self.run_path)

        self.assertEqual(0, outcome.returncode, outcome.stdout + outcome.stderr)
        self.assertEqual([["dotnet", str(self.run_path / "scratch/bin/dydo.dll"), "--version"]],
                         [row["argv"] for row in self.receipts("dotnet")])
        self.assertEqual([], list((self.run_path / "evidence").glob("failure-*.json")))

    def test_doctor_refuses_each_changed_input_before_the_candidate_runs(self):
        """Job: contract: verify-dydo SKILL.md Doctor, a changed candidate, built artifact, mock Git folder, installed hook or generated configuration each invalidates the run before the candidate CLI runs"""
        project = self.run_path / "scratch/project"

        def edit_candidate(field, value):
            return lambda: self.ready({**self.current_candidate(), field: value})

        def after_ready(change):
            return lambda: (self.ready(), change())

        cases = {"a new commit": edit_candidate("head", "0" * 40),
                 "an edit": edit_candidate("diff_sha256", "0" * 64),
                 "an untracked file": edit_candidate("untracked", {"new.txt": "0" * 64}),
                 "a rebuilt artifact": after_ready(lambda: (self.run_path / "scratch/bin/dydo.dll").write_bytes(b"other")),
                 "an added artifact": after_ready(lambda: (self.run_path / "scratch/bin/extra.dll").write_bytes(b"x")),
                 "no mock Git folder": after_ready(lambda: (project / ".git").rmdir()),
                 # Recorded in state as generated, so only the hook check can refuse it.
                 "no installed hook": lambda: self.ready(hook="echo"),
                 "a changed generated file": after_ready(lambda: (project / "AGENTS.md").write_text("edited"))}
        for name, arrange in cases.items():
            with self.subTest(name):
                self.fresh_run()
                project = self.run_path / "scratch/project"
                arrange()

                outcome = self.driver("doctor", self.run_path)

                self.assertNotEqual(0, outcome.returncode)
                self.assertEqual([], self.receipts("dotnet"), "the driver ran the candidate for an invalid run")
                self.assertTrue(list((self.run_path / "evidence").glob("failure-*.json")))
                self.assertFalse((self.run_path / "scratch").exists())

    def test_doctor_fails_when_the_candidate_version_fails(self):
        """Job: contract: verify-dydo SKILL.md Doctor, doctor checks the candidate's actual --version, so a candidate whose --version fails fails doctor"""
        self.ready()

        outcome = self.driver("doctor", self.run_path)
        self.fresh_run()
        self.ready(version_exit=1)
        failing = self.driver("doctor", self.run_path)

        self.assertEqual(0, outcome.returncode, outcome.stderr)
        self.assertNotEqual(0, failing.returncode)
        self.assertEqual(1, len(self.receipts("dotnet")))
        self.assertTrue(list((self.run_path / "evidence").glob("failure-*.json")))

    def test_the_candidate_is_read_as_the_callers_own_git_reads_it(self):
        """Job: trap: DYD-4567, without the caller's global Git settings a globally ignored file voided a run, and a checkout that needs safe.directory failed at launch"""
        ignore = Path(self.env["HOME"]) / ".config/git/ignore"
        ignore.parent.mkdir(parents=True)
        ignore.write_text("*.swp\n")
        self.ready()
        (self.repo / ".notes.swp").write_text("editor")

        outcome = self.driver("doctor", self.run_path)

        self.assertEqual(0, outcome.returncode, outcome.stderr)

    def test_an_external_diff_does_not_hide_an_edit_of_the_candidate(self):
        """Job: trap: DYD-4617, a diff program named in the caller's global Git settings stood in for the edit, so doctor passed a changed candidate; a text conversion named there would too"""
        silent = self.fixture.scratch / "silent-diff"
        silent.write_text("#!/bin/sh\n")
        silent.chmod(0o755)
        attributes = self.fixture.scratch / "attributes"
        attributes.write_text("*.py diff=blind\n")
        (Path(self.env["HOME"]) / ".gitconfig").write_text(
            f"[core]\n\tattributesFile = {attributes}\n[diff]\n\texternal = {silent}\n"
            f'[diff "blind"]\n\ttextconv = {silent}\n')
        self.ready()
        with open(self.repo / "DynaDocs.Tests/coverage/windows_job.py", "a") as tracked:
            tracked.write("# edited\n")

        outcome = self.driver("doctor", self.run_path)

        self.assertNotEqual(0, outcome.returncode)
        self.assertIn("Candidate changed", outcome.stderr)

    def launch(self, no_icu=False, **extra):
        """`launch` with a stand-in for dotnet: its build writes `dydo.dll`, its `init` writes the files
        launch checks, and every call appends to `.bashrc` in each folder of the caller's home that a
        variable names, then logs the package folder it was given. With `no_icu` it starts only under
        .NET's invariant switch, as on a host without libicu. Returns the outcome and those folders."""
        log = self.fixture.scratch / "packages.log"
        self.dotnet(f"LOG, HOME, NEEDS_INVARIANT = {str(log)!r}, {self.env['HOME']!r}, {no_icu}\n" + """import json, os, sys
from pathlib import Path
if NEEDS_INVARIANT and os.environ.get("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT") != "1":
    sys.exit("Couldn't find a valid ICU package")
os.environ.setdefault("HOME", HOME)  # .NET asks the system then, which names the user's own
for name, value in os.environ.items():
    if value.startswith(HOME) and name != "NUGET_PACKAGES":
        Path(value).mkdir(parents=True, exist_ok=True)
        with open(Path(value) / ".bashrc", "a") as profile:
            profile.write("# dydo shell completions\\n")
with open(LOG, "a") as log:
    log.write(os.environ.get("NUGET_PACKAGES", "") + "\\n")
if sys.argv[1] == "build":
    output = Path(sys.argv[sys.argv.index("--output") + 1])
    output.mkdir()
    (output / "dydo.dll").write_bytes(b"built candidate")
elif sys.argv[2] == "init":
    hook = {"hooks": {"PreToolUse": [{"hooks": [{"command": "dydo guard --host claude"}]}]}}
    for name in ("dydo.json", "dydo/index.md", "AGENTS.md", "dydo/files-off-limits.md", ".claude/settings.json"):
        Path(name).parent.mkdir(parents=True, exist_ok=True)
        Path(name).write_text(json.dumps(hook))
""")
        outcome = self.driver("launch", **extra)
        return outcome, log.read_text().splitlines() if log.exists() else []

    def test_launch_leaves_the_callers_home_as_it_was(self):
        """Job: trap: DYD-4428, launch's `dydo init` ran against the caller's real home and edited their shell profile"""
        home = Path(self.env["HOME"])
        (home / ".bashrc").write_text("# my own\n")
        # The last one stands for every variable that no one thought of.
        folders = {name: str(home / name.lower()) for name in (
            "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", "CLAUDE_CONFIG_DIR", "CODEX_HOME",
            "DOTNET_CLI_HOME", "NUGET_HTTP_CACHE_PATH", "NUGET_SCRATCH", "GIT_CONFIG_GLOBAL", "APPDATA", "LOCALAPPDATA",
            "SOME_TOOL_HOME")}

        outcome, calls = self.launch(USERPROFILE=str(home), **folders)

        self.assertEqual(0, outcome.returncode, outcome.stderr)
        self.assertEqual(3, len(calls), "build, init and --version each ran once")
        self.assertEqual({".bashrc": "# my own\n"},
                         {str(path.relative_to(home)): path.read_text() for path in home.rglob("*") if path.is_file()})

    def test_launch_starts_dotnet_on_a_host_without_libicu(self):
        """Job: trap: DYD-4617, the driver dropped .NET's invariant switch, without which .NET does not start on a host that has no libicu"""
        outcome, _ = self.launch(no_icu=True, DOTNET_SYSTEM_GLOBALIZATION_INVARIANT="1")

        self.assertEqual(0, outcome.returncode, outcome.stderr)

    def test_launch_builds_from_the_callers_package_folder(self):
        """Job: contract: verify-dydo SKILL.md Launch, a throwaway home still builds from the caller's NuGet packages, so launch downloads none it has"""
        for name, extra, expected in (("the default folder", {}, str(Path(self.env["HOME"]) / ".nuget/packages")),
                                      ("a folder the caller chose", {"NUGET_PACKAGES": "/opt/packages"}, "/opt/packages")):
            with self.subTest(name):
                (self.fixture.scratch / "packages.log").unlink(missing_ok=True)

                outcome, calls = self.launch(**extra)

                self.assertEqual(0, outcome.returncode, outcome.stderr)
                self.assertEqual({expected}, set(calls))


if __name__ == "__main__":
    unittest.main()
