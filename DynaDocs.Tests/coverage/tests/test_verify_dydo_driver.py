"""verify-dydo's driver, control_dydo.py, at its command line: what cleanup and doctor leave on disk.

The driver and its helpers are copied into a throwaway Git repository at their own relative paths,
so the checkout it owns is that repository, and its runs live under the case's own TMPDIR. A run is
laid out the way `launch` allocates one; no case builds a candidate.

Spec: skills/engineering/verify-dydo/SKILL.md, Doctor and Cleanup, and its launch paragraph
("Unconfirmed process cleanup retains scratch"; "A linked path causes refusal, not recursive
deletion"). Windows is not tested (Balazs, 16 Dec)."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import unittest

from facade_fixture import COVERAGE, FacadeRepository, git

SCRIPTS = COVERAGE.parents[1] / "skills/engineering/verify-dydo/scripts"


@unittest.skipUnless(sys.platform == "linux", "the driver's POSIX owner; Windows is not tested (16 Dec ruling)")
class VerifyDydoDriverTests(unittest.TestCase):
    def setUp(self):
        self.fixture = FacadeRepository(self)
        self.repo, self.env = self.fixture.scratch / "checkout", self.fixture.environment
        scripts = self.repo / "skills/engineering/verify-dydo/scripts"
        scripts.mkdir(parents=True)
        for name in ("control_dydo.py", "owned_process.py", "posix_owner.py"):
            shutil.copy2(SCRIPTS / name, scripts / name)
        (self.repo / "DynaDocs.Tests/coverage").mkdir(parents=True)
        shutil.copy2(COVERAGE / "windows_job.py", self.repo / "DynaDocs.Tests/coverage/windows_job.py")
        git(self.repo, "init", "--quiet", environment=self.env)
        git(self.repo, "add", ".", environment=self.env)
        git(self.repo, "commit", "--quiet", "-m", "fixture", environment=self.env)
        self.runs = Path(self.env["TMPDIR"]) / "dydo-verification"
        self.run_path = self.allocate("0" * 32)
        self.foreign = self.fixture.scratch / "foreign"
        self.foreign.mkdir()
        (self.foreign / "keep.txt").write_text("foreign")

    def allocate(self, name, checkout=None, parent=None):
        """A run as `launch` allocates it: owner, starting state, evidence and a scratch project."""
        run = (parent or self.runs) / name
        (run / "scratch/project").mkdir(parents=True)
        (run / "evidence").mkdir()
        (run / "scratch/project/file.txt").write_text("scratch")
        (run / "evidence/candidate.json").write_text("{}")
        owner = {"schema": 1, "run": str(run), "checkout": str(checkout or self.repo)}
        (run / "owner.json").write_text(json.dumps(owner))
        (run / "state.json").write_text(json.dumps({"phase": "starting"}))
        return run

    def driver(self, verb, run):
        return subprocess.run([sys.executable, str(self.repo / "skills/engineering/verify-dydo/scripts/control_dydo.py"),
                               verb, "--run", str(run)], cwd=self.repo, env=self.env, capture_output=True, text=True, timeout=120)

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
        linked = self.allocate("1" * 32)
        os.symlink(self.foreign, linked / "scratch/project/escape", target_is_directory=True)
        cases = {"scratch links outside the run": linked,
                 "owner names another checkout": self.allocate("2" * 32, checkout=self.fixture.scratch / "other"),
                 "run lies outside the driver's runs": self.allocate("3" * 32, parent=self.fixture.scratch / "loose"),
                 "run name is not a run id": self.allocate("not-a-run-id")}
        for name, run in cases.items():
            with self.subTest(name):
                outcome = self.driver("cleanup", run)

                self.assertNotEqual(0, outcome.returncode)
                self.assertEqual("scratch", (run / "scratch/project/file.txt").read_text())
                self.assertEqual("foreign", (self.foreign / "keep.txt").read_text())
                self.assertFalse((run / "evidence/cleanup.json").exists())

    def test_a_busy_run_belongs_to_its_live_driver(self):
        """Job: contract: verify-dydo SKILL.md Cleanup, a busy run belongs to the live driver; its lock and scratch stay"""
        (self.run_path / "busy").write_text("live driver")

        outcome = self.driver("cleanup", self.run_path)

        self.assertNotEqual(0, outcome.returncode)
        self.assertEqual("live driver", (self.run_path / "busy").read_text())
        self.assertTrue((self.run_path / "scratch/project/file.txt").exists())

    def test_unconfirmed_process_cleanup_retains_scratch_for_inspection(self):
        """Job: contract: verify-dydo SKILL.md launch, unconfirmed process cleanup retains scratch for inspection"""
        receipt = self.run_path / "evidence/cli-1"
        receipt.mkdir()
        (receipt / "result.json").write_text(json.dumps({"cleanup_confirmed": False}))

        outcome = self.driver("cleanup", self.run_path)

        self.assertNotEqual(0, outcome.returncode)
        self.assertTrue((self.run_path / "scratch/project/file.txt").exists())
        self.assertFalse((self.run_path / "evidence/cleanup.json").exists())

    def ready(self, candidate=None, hook="dydo guard --host claude", version_exit=0):
        """A launched run that passes every Doctor check: the candidate as committed, a built
        `dydo.dll` whose hash state records, the mock Git folder, the hook init installs and the
        generated files' hashes. The `dotnet` on the case's PATH is a stand-in that prints a version
        and exits with `version_exit`."""
        project = self.run_path / "scratch/project"
        (project / ".git").mkdir()
        (project / ".claude").mkdir()
        (project / ".claude/settings.json").write_text(json.dumps(
            {"hooks": {"PreToolUse": [{"hooks": [{"command": hook}]}]}}))
        fixture = {}
        for name in ("dydo.json", "dydo/index.md", "AGENTS.md", "dydo/files-off-limits.md", ".claude/settings.json"):
            (project / name).parent.mkdir(parents=True, exist_ok=True)
            if not (project / name).exists():
                (project / name).write_text("fixture")
            fixture[name] = hashlib.sha256((project / name).read_bytes()).hexdigest()
        (self.run_path / "scratch/bin").mkdir()
        (self.run_path / "scratch/bin/dydo.dll").write_bytes(b"built candidate")
        build = {"dydo.dll": hashlib.sha256(b"built candidate").hexdigest()}
        (self.run_path / "state.json").write_text(json.dumps(
            {"phase": "ready", "candidate": candidate or self.current_candidate(), "build": build, "fixture": fixture}))
        dotnet = self.fixture.bin / "dotnet"
        dotnet.write_text(f"#!{sys.executable}\nprint('4.0.0-standin')\nraise SystemExit({version_exit})\n")
        dotnet.chmod(0o755)

    def current_candidate(self):
        head = subprocess.run(["git", "-C", str(self.repo), "rev-parse", "HEAD"], env=self.env, check=True,
                              capture_output=True, text=True).stdout
        return {"head": head.strip(), "diff_sha256": hashlib.sha256(b"").hexdigest(), "untracked": {}}

    def candidate_ran(self):
        receipts = [json.loads(path.read_text()) for path in (self.run_path / "evidence").glob("*.json")]
        return [row for row in receipts if row.get("argv", [""])[0] == "dotnet"]

    def fresh_run(self):
        """A fresh run in place of the last one, so each subcase starts from launch's layout."""
        shutil.rmtree(self.run_path)
        self.run_path = self.allocate("0" * 32)

    def test_doctor_on_the_unchanged_candidate_runs_its_version_and_passes(self):
        """Job: contract: verify-dydo SKILL.md Doctor, the must-allow twin: an unchanged run passes every check, runs the candidate's actual --version and exits 0"""
        self.ready()

        outcome = self.driver("doctor", self.run_path)

        self.assertEqual(0, outcome.returncode, outcome.stdout + outcome.stderr)
        self.assertEqual([["dotnet", str(self.run_path / "scratch/bin/dydo.dll"), "--version"]],
                         [row["argv"] for row in self.candidate_ran()])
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
                self.assertEqual([], self.candidate_ran(), "the driver ran the candidate for an invalid run")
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
        self.assertEqual(1, len(self.candidate_ran()))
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

    def launch(self, **extra):
        """`launch` with a stand-in for dotnet: its build writes `dydo.dll`, its `init` writes the files
        launch checks, and every call appends to `.bashrc` in each folder of the caller's home that a
        variable names, then logs the package folder it was given. Returns the outcome and those folders."""
        log = self.fixture.scratch / "packages.log"
        dotnet = self.fixture.bin / "dotnet"
        dotnet.write_text(f"#!{sys.executable}\nLOG, HOME = {str(log)!r}, {self.env['HOME']!r}\n" + """import json, os, sys
from pathlib import Path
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
        dotnet.chmod(0o755)
        outcome = subprocess.run([sys.executable, str(self.repo / "skills/engineering/verify-dydo/scripts/control_dydo.py"),
                                  "launch"], cwd=self.repo, env={**self.env, **extra}, capture_output=True, text=True,
                                 timeout=120)
        return outcome, log.read_text().splitlines()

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
