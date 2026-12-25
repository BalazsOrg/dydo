"""verify-dydo's driver when something ends early: a signal, a deadline, a child that cannot start, a dead driver.

Driven at control_dydo.py's command line; only the deadline goes to posix_owner.py itself, since the
driver's shortest is 30 seconds. A case signals the driver it started, and that driver's stand-ins
only when their command line names the case's own folder. They end by themselves once that folder is
gone, so a case that fails leaves none.

Spec: skills/engineering/verify-dydo/SKILL.md, Launch and Cleanup. macOS and Windows are not tested."""
import json
import os
from pathlib import Path
import shutil
import signal
import subprocess
import sys
import time
import unittest

from facade_fixture import alive
from verify_dydo_fixture import SCRIPTS, DriverCheckout

# The candidate's stand-in: starts a second process in its group, names both in the case's log, then waits or leaves.
FAMILY = """import os, subprocess, sys
from pathlib import Path
WAIT = '''import pathlib, sys, time
for _ in range(1200):
    if not pathlib.Path(sys.argv[1]).exists():
        break
    time.sleep(0.05)
'''
log = Path({log!r})
member = subprocess.Popen([sys.executable, "-c", WAIT, str(log.parent)],
                          stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
log.with_suffix(".part").write_text(f"{{os.getpid()}} {{member.pid}}")
log.with_suffix(".part").replace(log)
if {stays}:
    sys.argv[1:] = [str(log.parent)]
    exec(WAIT)
"""

# The driver, sent SIGTERM at two moments no outsider can hit: its candidate has started but is not yet
# watched, and its cleanup is about to delete scratch.
SIGNALLED = """import os, shutil, signal, subprocess, sys, time
from pathlib import Path
sys.path.insert(0, {scripts!r})
real_start, real_delete = subprocess.Popen, shutil.rmtree

def start(argv, *arguments, **options):
    child = real_start(argv, *arguments, **options)
    if argv[0].endswith("dotnet"):
        while not Path({log!r}).exists():
            time.sleep(0.02)
        os.kill(os.getpid(), signal.SIGTERM)
    return child

def delete(*arguments, **options):
    os.kill(os.getpid(), signal.SIGTERM)
    return real_delete(*arguments, **options)

subprocess.Popen, shutil.rmtree = start, delete
import control_dydo
raise SystemExit(control_dydo.main())
"""

# The owner with a deadline of a minute, and a clock that is past it once the stand-ins run.
OVERDUE = """import os, sys, time, types
from pathlib import Path
sys.path.insert(0, {scripts!r})
import posix_owner
posix_owner.time = types.SimpleNamespace(monotonic=lambda: time.monotonic() + 100 * Path({log!r}).exists())
posix_owner.posix_owned(["dotnet"], cwd=".", env=dict(os.environ), input="", output=Path(sys.argv[1]), timeout=60)
"""


@unittest.skipUnless(sys.platform == "linux", "the driver's POSIX owner; Windows is not tested (16 Dec ruling)")
class VerifyDydoLifetimeTests(DriverCheckout, unittest.TestCase):
    def setUp(self):
        super().setUp()
        self.log = self.fixture.scratch / "family.pids"
        for number in (signal.SIGTERM, signal.SIGHUP, signal.SIGINT):
            # A shell's background job ignores SIGINT, and a child would inherit that; a caught signal it would not.
            self.addCleanup(signal.signal, number, signal.signal(number, signal.default_int_handler))

    def family(self, stays=True):
        """Make the stand-ins the candidate."""
        self.log.unlink(missing_ok=True)
        self.dotnet(FAMILY.format(log=str(self.log), stays=stays))

    def pids(self):
        return [int(pid) for pid in self.log.read_text().split()]

    def end_family(self):
        for pid in self.pids():
            try:
                handle = os.pidfd_open(pid)
            except ProcessLookupError:
                continue
            try:
                # The handle stays with one process, so what the command line shows is what the signal reaches.
                if str(self.fixture.scratch).encode() in Path(f"/proc/{pid}/cmdline").read_bytes():
                    signal.pidfd_send_signal(handle, signal.SIGKILL)
            except (ProcessLookupError, FileNotFoundError):
                pass
            finally:
                os.close(handle)
        self.until(lambda: not any(alive(pid) for pid in self.pids()), "the stand-ins did not end")

    def until(self, condition, message):
        deadline = time.monotonic() + 60
        while not condition():
            self.assertLess(time.monotonic(), deadline, message)
            time.sleep(0.02)

    def running_doctor(self):
        """A doctor whose candidate runs with a process of its own; returns the driver."""
        self.ready()
        self.family()
        driver = subprocess.Popen(self.command("doctor", self.run_path), cwd=self.repo, env=self.env,
                                  stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
        self.addCleanup(driver.communicate)
        self.addCleanup(driver.kill)
        self.until(lambda: self.log.exists() or driver.poll() is not None, "the candidate never started")
        self.assertIsNone(driver.poll(), "doctor ended before its candidate ran")
        return driver

    def assert_ended_cleanly(self):
        self.assertEqual([], [pid for pid in self.pids() if alive(pid)], "the candidate still runs")
        results = [json.loads(path.read_text()) for path in (self.run_path / "evidence").glob("doctor-*/result.json")]
        self.assertEqual([("KeyboardInterrupt", True)],
                         [(row["failure_category"], row["cleanup_confirmed"]) for row in results])
        self.assertFalse((self.run_path / "busy").exists())
        self.assertFalse((self.run_path / "scratch").exists())

    def test_a_terminated_driver_stops_its_child_and_frees_the_run(self):
        """Job: trap: DYD-4469 point 2, SIGTERM, which the page's own `timeout` sends, left the child running and the run locked for good"""
        for number in (signal.SIGTERM, signal.SIGHUP, signal.SIGINT):
            with self.subTest(number.name):
                self.fresh_run()
                driver = self.running_doctor()

                driver.send_signal(number)
                driver.send_signal(number)  # `timeout` signals its child twice
                driver.wait(timeout=60)

                self.assertNotEqual(0, driver.returncode)
                self.assert_ended_cleanly()
                self.assertEqual(0, self.driver("cleanup", self.run_path).returncode)

    def test_a_signal_cannot_cut_a_childs_start_or_the_cleanup_short(self):
        """Job: trap: DYD-4582, a signal right after the child's start would leave it running in a run that reads as clean, and a second one would leave scratch behind"""
        self.ready()
        self.family()
        script = self.fixture.scratch / "signalled.py"
        script.write_text(SIGNALLED.format(
            scripts=str(self.repo / "skills/engineering/verify-dydo/scripts"), log=str(self.log)))

        outcome = subprocess.run([sys.executable, str(script), "doctor", "--run", str(self.run_path)], cwd=self.repo,
                                 env=self.env, capture_output=True, text=True, timeout=120)

        self.assertIn("KeyboardInterrupt", outcome.stderr)
        self.assert_ended_cleanly()

    def test_a_busy_run_belongs_to_its_live_driver(self):
        """Job: contract: verify-dydo SKILL.md Cleanup, a busy run belongs to its live driver; its lock and scratch stay"""
        driver = self.running_doctor()
        # Paused, with its child gone: nothing but the driver's lock now says that the run is taken.
        driver.send_signal(signal.SIGSTOP)
        self.end_family()

        outcome = self.driver("cleanup", self.run_path)

        self.assertNotEqual(0, outcome.returncode, "cleanup took a live driver's run")
        self.assertIn(f"driver {driver.pid} holds this run", outcome.stderr)
        self.assertEqual(str(driver.pid), (self.run_path / "busy").read_text())
        self.assertTrue((self.run_path / "scratch/project/file.txt").exists())

    def test_a_killed_drivers_run_is_free_once_its_child_is_gone(self):
        """Job: trap: DYD-4469 point 2, a dead driver's `busy` file blocked cleanup for good; its live child still must block every command"""
        driver = self.running_doctor()
        driver.kill()
        driver.wait(timeout=60)
        self.dotnet("print('4.0.0-standin')\n")

        # Twice: a refused takeover leaves the dead driver's pid, or the next command would take the run.
        for verb in ("doctor", "doctor", "cleanup"):
            early = self.driver(verb, self.run_path)

            self.assertNotEqual(0, early.returncode, f"{verb} took the run while a child ran in it")
            self.assertIn(str(self.pids()[0]), early.stderr)
            self.assertTrue((self.run_path / "scratch/project/file.txt").exists(), "scratch went while a child ran in it")

        self.end_family()
        late = self.driver("cleanup", self.run_path)

        self.assertEqual(0, late.returncode, late.stderr)
        self.assertFalse((self.run_path / "scratch").exists())
        self.assertFalse((self.run_path / "busy").exists())

    def test_a_child_that_cannot_start_is_reported_as_itself_and_the_run_can_be_cleaned(self):
        """Job: trap: DYD-4469 point 4, a program that could not start left the run `cleanup unconfirmed` for good, though no process existed"""
        self.ready()
        git, real = self.fixture.bin / "git", os.readlink(self.fixture.bin / "git")
        git.unlink()
        git.write_bytes(b"not a program")
        git.chmod(0o755)

        outcome = self.driver("doctor", self.run_path)
        git.unlink()
        git.symlink_to(real)
        cleanup = self.driver("cleanup", self.run_path)

        self.assertNotEqual(0, outcome.returncode)
        self.assertIn("Exec format error", outcome.stderr.splitlines()[-1])
        self.assertEqual(0, cleanup.returncode, cleanup.stderr)
        self.assertFalse((self.run_path / "scratch").exists())

    def test_a_deadline_ends_a_process_that_outlived_the_child_that_started_it(self):
        """Job: contract: verify-dydo SKILL.md Launch, a timeout terminates everything the owner holds and checks exit and output drain, a descendant whose parent has exited included"""
        self.family(stays=False)
        script = self.fixture.scratch / "overdue.py"
        script.write_text(OVERDUE.format(scripts=str(SCRIPTS), log=str(self.log)))
        output = self.fixture.scratch / "owned"

        outcome = subprocess.run([sys.executable, str(script), str(output)], cwd=self.fixture.scratch, env=self.env,
                                 capture_output=True, text=True, timeout=120)

        self.assertIn("TimeoutExpired", outcome.stderr)
        self.assertEqual([], [pid for pid in self.pids() if alive(pid)])
        result = json.loads((output / "result.json").read_text())
        self.assertEqual(("timeout", True), (result["failure_category"], result["cleanup_confirmed"]))

    def test_the_folder_of_runs_is_the_callers_alone(self):
        """Job: contract: verify-dydo SKILL.md Launch, the folder of runs is the caller's own, mode 0700, and one that others can enter is refused with nothing written to it (DYD-4469 point 5)"""
        shutil.rmtree(self.runs)
        self.dotnet("raise SystemExit(1)\n")

        self.driver("launch")
        self.assertEqual(0o700, self.runs.stat().st_mode & 0o777)
        runs = sorted(self.runs.iterdir())
        self.runs.chmod(0o777)
        refused = [self.driver("launch"), self.driver("cleanup", runs[0])]

        for outcome in refused:
            self.assertNotEqual(0, outcome.returncode)
            self.assertIn(f"{self.runs} is open to other users", outcome.stderr)
        self.assertEqual(runs, sorted(self.runs.iterdir()))


if __name__ == "__main__":
    unittest.main()
