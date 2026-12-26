"""The isolated test runner, run_tests.py, driven at its command line in a throwaway repository.

run_tests.py and the facade it takes its memory cap from are copied into a fresh Git repository, so
that repository is the one it snapshots. A stand-in `dotnet` on the case's PATH plays the suite: it
reports what it saw and exits as the case says. The environment is built from nothing (see
facade_fixture), so the temp folder the snapshots go to is the case's own.

Spec: dydo/reference/coverage-tools-running.md (Declared rows: the runner's snapshot, marker,
cleanup and pruning; Memory cap) and run_tests.py's usage docstring, which promises the dirty and
untracked working state in the run. Windows is not tested (Balazs, 16 Dec)."""
from datetime import datetime, timedelta, timezone
import json
import os
from pathlib import Path
import shutil
import signal
import subprocess
import sys
import time
import unittest

from facade_fixture import COVERAGE, RUNNER_FILES, FacadeRepository, git

DOTNET = """import json, os, sys, time
from pathlib import Path
home = Path(os.environ["HOME"])
shell = os.environ.get("SHELL", "")
profile = {"zsh": home / ".zshrc", "bash": home / ".bashrc"}.get(shell.rsplit("/", 1)[-1])
if profile is not None:
    with open(profile, "a") as stream:
        stream.write("# dydo completions\\n")
here = Path.cwd()
skills = {root: sorted((item.name, (here / root / item.name / "SKILL.md").resolve().is_relative_to(here.resolve()))
                       for item in (here / root).iterdir()) if (here / root).is_dir() else None
          for root in (".claude/skills", ".agents/skills")}
marker = here / ".dydo-test-worktree.json"
Path(os.environ["STAND_IN_REPORT"]).write_text(json.dumps({
    "cwd": str(here), "argv": sys.argv[1:], "pid": os.getpid(), "skills": skills,
    "uncommitted": (here / "uncommitted.txt").read_text() if (here / "uncommitted.txt").exists() else None,
    "modified": (here / "tracked.txt").read_text(), "deleted": (here / "deleted.txt").exists(),
    "marker": json.loads(marker.read_text()) if marker.exists() else None,
    "env": {key: os.environ.get(key) for key in ("SHELL", "DYDO_PROBE", "MSBUILDDISABLENODEREUSE",
            "DOTNET_CLI_USE_MSBUILD_SERVER", "UseSharedCompilation")}}))
mode, _, value = os.environ.get("STAND_IN_MODE", "exit:0").partition(":")
oom = os.environ.get("STAND_IN_OOM")
if oom:
    Path(oom).write_text("oom 1\\noom_kill 1\\n")
if mode == "hang":
    # A real suite runs its tests in a child of its own (testhost), which outlives a killed parent.
    import subprocess
    # Its streams are detached, so a surviving grandchild holds no pipe of the case open.
    grandchild = subprocess.Popen([sys.executable, "-c", "import time\\nwhile True: time.sleep(0.05)"],
                                  stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    Path(os.environ["STAND_IN_REPORT"]).with_name("grandchild.pid").write_text(str(grandchild.pid))
    while True:
        time.sleep(0.05)
sys.exit(int(value))
"""


@unittest.skipUnless(sys.platform == "linux", "the stand-in dotnet is a POSIX script; Windows is not tested (16 Dec ruling)")
class IsolatedRunnerTests(unittest.TestCase):
    def setUp(self):
        self.fixture = FacadeRepository(self)
        self.repo, self.env = self.fixture.scratch / "project", self.fixture.environment
        (self.repo / "DynaDocs.Tests/coverage").mkdir(parents=True)
        for name in ("run_tests.py", "gap_check.py", *RUNNER_FILES):
            shutil.copy2(COVERAGE / name, self.repo / "DynaDocs.Tests/coverage" / name)
        (self.repo / "skills/craft/alpha").mkdir(parents=True)
        (self.repo / "skills/craft/alpha/SKILL.md").write_text("alpha")
        (self.repo / ".gitignore").write_text(".claude/skills/\n.agents/skills/\n")
        for name in ("DynaDocs.sln", "tracked.txt", "deleted.txt"):
            (self.repo / name).write_text("committed\n")
        git(self.repo, "init", "--quiet", environment=self.env)
        git(self.repo, "add", ".", environment=self.env)
        git(self.repo, "commit", "--quiet", "-m", "fixture", environment=self.env)
        (self.repo / "uncommitted.txt").write_text("working state\n")
        (self.repo / "tracked.txt").write_text("modified\n")
        (self.repo / "deleted.txt").unlink()
        dotnet = self.fixture.bin / "dotnet"
        dotnet.write_text(f"#!{sys.executable}\n" + DOTNET)
        dotnet.chmod(0o755)
        self.report = self.fixture.scratch / "report.json"
        self.env["STAND_IN_REPORT"] = str(self.report)

    def command(self, *arguments):
        return [sys.executable, str(self.repo / "DynaDocs.Tests/coverage/run_tests.py"), *arguments]

    def run_tests(self, *arguments, mode="exit:0", **variables):
        environment = {**self.env, "STAND_IN_MODE": mode, **variables}
        result = subprocess.run(self.command(*arguments), cwd=self.repo, env=environment,
                                capture_output=True, text=True, timeout=120)
        seen = json.loads(self.report.read_text()) if self.report.exists() else None
        self.report.unlink(missing_ok=True)
        return result, seen

    def snapshots(self):
        temp = Path(self.env["TMPDIR"])
        return sorted(path.name for path in temp.iterdir() if path.name.startswith("dydo-test-"))

    def registered(self):
        listed = subprocess.run(["git", "-C", str(self.repo), "worktree", "list", "--porcelain"], env=self.env,
                                check=True, capture_output=True, text=True).stdout
        return [line for line in listed.splitlines() if line.startswith("worktree ")][1:]

    def test_the_suites_exit_code_is_the_runners(self):
        """Job: contract: run_tests.py usage, a plain isolated dotnet test run whose exit code is the caller's"""
        for code in (0, 1, 7):
            with self.subTest(exit_code=code):
                result, seen = self.run_tests(mode=f"exit:{code}")

                self.assertEqual(code, result.returncode, result.stdout + result.stderr)
                self.assertEqual(["test", "DynaDocs.sln"], seen["argv"][:2])

    def test_the_run_sees_the_working_state_in_a_snapshot_of_its_own(self):
        """Job: contract: run_tests.py usage, dirty, untracked and deleted files reach the run, which runs in a snapshot outside the checkout"""
        result, seen = self.run_tests("--", "--filter", "Name~A B")

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertNotEqual(self.repo.resolve(), Path(seen["cwd"]).resolve())
        self.assertTrue(Path(seen["cwd"]).resolve().is_relative_to(Path(self.env["TMPDIR"]).resolve()))
        self.assertTrue(Path(seen["cwd"]).name.startswith("dydo-test-"))
        self.assertEqual(("working state\n", "modified\n", False), (seen["uncommitted"], seen["modified"], seen["deleted"]))
        self.assertEqual(["--filter", "Name~A B"], seen["argv"][2:4])

    def test_the_snapshot_is_marked_before_anything_runs_in_it(self):
        """Job: contract: coverage-tools-running.md Declared rows, the runner marks its snapshot with a schema-versioned marker before running anything in it"""
        result, seen = self.run_tests()

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual(1, seen["marker"]["schema"])
        created = datetime.strptime(seen["marker"]["createdAtUtc"], "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=timezone.utc)
        self.assertLess(abs(datetime.now(timezone.utc) - created), timedelta(minutes=5))

    def test_host_skill_discovery_folders_are_materialized_inside_the_snapshot(self):
        """Job: contract: coverage-tools-running.md Declared rows, the snapshot gets .claude/skills and .agents/skills whose skills resolve inside it, whether the checkout has them or not"""
        for mirrored in (False, True):
            with self.subTest(checkout_has_host_folders=mirrored):
                if mirrored:
                    for root in (".claude/skills", ".agents/skills"):
                        (self.repo / root).mkdir(parents=True)
                        os.symlink(Path("../../skills/craft/alpha"), self.repo / root / "alpha")

                result, seen = self.run_tests()

                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertEqual({".claude/skills": [["alpha", True]], ".agents/skills": [["alpha", True]]}, seen["skills"])

    def test_the_snapshot_is_removed_on_every_exit_path(self):
        """Job: contract: coverage-tools-running.md Declared rows, the snapshot is removed after a passing suite, a failing suite and an exception"""
        for mode in ("exit:0", "exit:1", "exception"):
            with self.subTest(mode=mode):
                if mode == "exception":
                    (self.fixture.bin / "dotnet").rename(self.fixture.scratch / "dotnet.away")

                result, _ = self.run_tests(mode=mode if mode != "exception" else "exit:0")

                if mode == "exception":
                    self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
                    (self.fixture.scratch / "dotnet.away").rename(self.fixture.bin / "dotnet")
                self.assertEqual([], self.snapshots(), result.stdout + result.stderr)
                self.assertEqual([], self.registered())

    def test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot(self):
        """Job: contract: coverage-tools-running.md Declared rows and run_tests.py's cleanup, an interrupt ends the run's processes, its suite's own children included, removes the snapshot and exits 130"""
        # The runner's streams go to a file, so waiting for it never waits for a pipe a survivor holds.
        output = self.fixture.scratch / "runner-output.txt"
        grandchild = self.report.with_name("grandchild.pid")
        pids, exited = [], None
        with output.open("w") as stream:
            process = subprocess.Popen(self.command(), cwd=self.repo, env={**self.env, "STAND_IN_MODE": "hang"},
                                       stdout=stream, stderr=subprocess.STDOUT)
            try:
                deadline = time.monotonic() + 60
                while not grandchild.exists() and time.monotonic() < deadline:
                    time.sleep(0.05)
                time.sleep(0.1)
                pids = [json.loads(self.report.read_text())["pid"], int(grandchild.read_text())]

                process.send_signal(signal.SIGINT)
                exited = process.wait(timeout=60)
                # Liveness is read here, before the cleanup below ends whatever the run left behind.
                survivors = [alive(pid) for pid in pids]
            finally:
                for pid in pids:
                    if alive(pid):
                        os.kill(pid, signal.SIGKILL)
                if process.poll() is None:
                    process.kill()
                    process.wait(timeout=10)

        self.assertEqual([False, False], survivors, "a process of the suite (the stand-in, then its child) outlived the run")
        self.assertEqual(130, exited, output.read_text())
        self.assertEqual([], self.snapshots())
        self.assertEqual([], self.registered())

    def test_startup_prunes_only_marked_snapshots_older_than_the_configured_age(self):
        """Job: contract: coverage-tools-running.md Declared rows, startup prunes a marked dydo-test-* snapshot older than a configurable age, never an unmarked or a young one"""
        temp = Path(self.env["TMPDIR"])
        now = datetime.now(timezone.utc)
        ages = {"dydo-test-old": timedelta(minutes=10), "dydo-test-young": timedelta(seconds=5),
                "dydo-test-unmarked": None, "other-old": timedelta(minutes=10)}
        for name, age in ages.items():
            git(self.repo, "worktree", "add", "--quiet", "--detach", str(temp / name), "HEAD", environment=self.env)
            if age is not None:
                stamp = (now - age).strftime("%Y-%m-%dT%H:%M:%SZ")
                (temp / name / ".dydo-test-worktree.json").write_text(json.dumps({"schema": 1, "pid": 1, "createdAtUtc": stamp}))

        result, _ = self.run_tests(DYDO_TEST_WORKTREE_STALE_SECONDS="300")

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual(["dydo-test-unmarked", "dydo-test-young"], self.snapshots())
        self.assertTrue((temp / "other-old").is_dir())

    def test_the_run_writes_no_shell_profile_and_carries_no_dydo_variable(self):
        """Job: trap: DYD-101, shell completion setup in the suite never reaches the caller's profile, and no DYDO_ variable reaches the suite"""
        (Path(self.env["HOME"]) / ".bashrc").write_text("# the caller's own profile\n")
        for shell in ("/bin/bash", "/usr/bin/zsh"):
            with self.subTest(shell=shell):
                result, seen = self.run_tests(SHELL=shell, DYDO_PROBE="leak")

                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertEqual(["# the caller's own profile\n"], [path.read_text() for path in sorted(Path(self.env["HOME"]).iterdir())])
                self.assertIsNone(seen["env"]["DYDO_PROBE"])

    def test_the_suite_starts_no_build_server(self):
        """Job: contract: coverage-tools-running.md Memory cap, the runner's .NET children get MSBUILDDISABLENODEREUSE=1, DOTNET_CLI_USE_MSBUILD_SERVER=0 and UseSharedCompilation=false"""
        result, seen = self.run_tests()

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual({"MSBUILDDISABLENODEREUSE": "1", "DOTNET_CLI_USE_MSBUILD_SERVER": "0", "UseSharedCompilation": "false"},
                         {key: seen["env"][key] for key in ("MSBUILDDISABLENODEREUSE", "DOTNET_CLI_USE_MSBUILD_SERVER", "UseSharedCompilation")})

    def test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed(self):
        """Job: trap: DYD-2499, a C# campaign that ends without a report exits 2 and says its measurement or collection failed, never that its tests failed"""
        for name in ("held_directory.py", "windows_job.py"):
            shutil.copy2(COVERAGE / name, self.repo / "DynaDocs.Tests/coverage" / name)
        (self.repo / "DynaDocs.Tests/coverage/csharp_coverage.py").write_text(
            "import sys\n\ndef snapshot_artifacts(worktree, artifacts):\n    return []\n\n"
            "if __name__ == '__main__':\n    sys.exit(2)\n")
        git(self.repo, "add", ".", environment=self.env)
        git(self.repo, "commit", "--quiet", "-m", "campaign stand-in", environment=self.env)
        output = self.fixture.scratch / "assurance"

        result, _ = self.run_tests("--assurance-output", str(output))

        self.assertEqual(2, result.returncode, result.stdout + result.stderr)
        self.assertNotRegex(result.stdout + result.stderr, r"(?i)tests? failed")
        self.assertRegex(result.stdout + result.stderr, r"(?i)\b(measurement|collection)\b[^\n]*\bfailed\b[^\n]*\bno report\b")
        self.assertTrue((output / "identities.json").is_file())
        self.assertEqual([], self.snapshots())

    def test_a_direct_run_takes_the_facades_cap_and_refuses_a_raised_one(self):
        """Job: contract: coverage-tools-running.md Memory cap, run_tests.py applies the facade's cap when run directly; a raised DYDO_MEMORY_MAX exits 2 before the suite runs"""
        refused, refused_seen = self.run_tests(DYDO_MEMORY_MAX="16G")
        capped, _ = self.run_tests(DYDO_MEMORY_MAX="4G")

        self.assertEqual(2, refused.returncode, refused.stdout + refused.stderr)
        self.assertIsNone(refused_seen)
        self.assertIn("a cap hit is a finding; raising the cap is not allowed", refused.stderr)
        self.assertEqual(0, capped.returncode, capped.stdout + capped.stderr)
        self.assertIn("memory cap unavailable: ", capped.stderr)


@unittest.skipUnless(sys.platform == "linux", "the cgroup v2 cap is Linux's; Windows is not tested (16 Dec ruling)")
class DirectRunCapHitTests(unittest.TestCase):
    """run_tests.py run directly, its cap read from a fixture cgroup tree (see facade_fixture)."""

    setUp, snapshots = IsolatedRunnerTests.setUp, IsolatedRunnerTests.snapshots

    BOOTSTRAP = ("import sys\nfrom pathlib import Path\nfolder, root, own = sys.argv[1:4]\ndel sys.argv[1:4]\n"
                 "sys.path.insert(0, folder)\nimport code_check_memory\n"
                 "code_check_memory.CGROUP_ROOT, code_check_memory.SELF_CGROUP = Path(root), Path(own)\n"
                 "import run_tests\nrun_tests.capped_main()\n")

    def test_an_oom_kill_during_a_direct_run_fails_it_with_the_finding(self):
        """Job: contract: coverage-tools-running.md Memory cap, run_tests.py applies the facade's cap when it runs directly, so an OOM kill under that cap fails the run with the finding"""
        scope = self.fixture.cgroup_root / "user.slice/user-1000.slice/user@1000.service/app.slice/outer.scope"
        (scope / "caller").mkdir(parents=True)
        for name, text in (("memory.max", f"{4 * 1024 ** 3}\n"), ("memory.swap.max", "0\n"), ("memory.events", "oom 0\noom_kill 0\n")):
            (scope / name).write_text(text)
        own = self.fixture.scratch / "self-cgroup"
        own.write_text("0::/" + str((scope / "caller").relative_to(self.fixture.cgroup_root)) + "\n")
        systemctl = self.fixture.bin / "systemctl"
        systemctl.write_text(f"#!{sys.executable}\nprint('continue')\n")
        systemctl.chmod(0o755)
        command = [sys.executable, "-c", self.BOOTSTRAP, str(self.repo / "DynaDocs.Tests/coverage"),
                   str(self.fixture.cgroup_root), str(own)]

        result = subprocess.run(command, cwd=self.repo, env={**self.env, "STAND_IN_OOM": str(scope / "memory.events")},
                                capture_output=True, text=True, timeout=120)

        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn("memory cap hit", result.stderr)
        self.assertEqual([], self.snapshots())


def alive(pid):
    """Running: neither a zombie its parent has yet to reap (Z) nor one being removed at this instant (X)."""
    try:
        os.kill(pid, 0)
    except ProcessLookupError:
        return False
    try:
        return not Path(f"/proc/{pid}/stat").read_text().split(") ")[-1].startswith(("Z", "X"))
    except OSError:
        return False


if __name__ == "__main__":
    unittest.main()
