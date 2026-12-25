"""verify-dydo's driver when something ends early: a signal, a deadline, a child that cannot start, a dead driver.

Driven at control_dydo.py's command line; only the deadline goes to posix_owner.py itself, since the
driver's shortest is 30 seconds. Every process signalled here is a child this file started: the
driver by its own pid, and what the driver started only through it.

Spec: skills/engineering/verify-dydo/SKILL.md, Launch and Cleanup. macOS and Windows are not tested."""
import json
import os
import shutil
import signal
import subprocess
import sys
import time
import unittest

from facade_fixture import alive
from verify_dydo_fixture import SCRIPTS, DriverCheckout

# Starts a second process in its own group, names both in $LOG, then waits or, with `leave`, exits at once.
FAMILY = """import os, subprocess, sys, time
from pathlib import Path
member = subprocess.Popen([sys.executable, "-c", "import time; time.sleep({seconds})"],
                          stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
log = Path({log!r})
log.with_suffix(".part").write_text(f"{{os.getpid()}} {{member.pid}}")
log.with_suffix(".part").replace(log)
{then}
"""


@unittest.skipUnless(sys.platform == "linux", "the driver's POSIX owner; Windows is not tested (16 Dec ruling)")
class VerifyDydoLifetimeTests(DriverCheckout, unittest.TestCase):
    def family(self, then="time.sleep(60)", seconds=60):
        self.log = self.fixture.scratch / "family.pids"
        self.log.unlink(missing_ok=True)
        return FAMILY.format(log=str(self.log), then=then, seconds=seconds)

    def until(self, condition, message):
        deadline = time.monotonic() + 30
        while not condition():
            self.assertLess(time.monotonic(), deadline, message)
            time.sleep(0.02)

    def running_doctor(self):
        """A doctor whose candidate runs with a process of its own; returns the driver and both pids."""
        for number in (signal.SIGTERM, signal.SIGHUP, signal.SIGINT):
            # A shell's background job ignores SIGINT, and a child would inherit that; a caught signal it would not.
            self.addCleanup(signal.signal, number, signal.signal(number, signal.default_int_handler))
        self.ready()
        self.dotnet(self.family())
        driver = subprocess.Popen(self.command("doctor", self.run_path), cwd=self.repo, env=self.env,
                                  stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
        self.addCleanup(driver.communicate)
        self.addCleanup(driver.kill)
        self.until(lambda: self.log.exists() or driver.poll() is not None, "the candidate never started")
        self.assertIsNone(driver.poll(), "doctor ended before its candidate ran")
        return driver, [int(pid) for pid in self.log.read_text().split()]

    def test_a_terminated_driver_stops_its_child_and_frees_the_run(self):
        """Job: trap: DYD-4469 point 2, SIGTERM, which the page's own `timeout` sends, left the child running and the run locked for good"""
        for number in (signal.SIGTERM, signal.SIGHUP, signal.SIGINT):
            with self.subTest(number.name):
                self.fresh_run()
                driver, family = self.running_doctor()

                driver.send_signal(number)
                driver.send_signal(number)  # `timeout` signals its child twice
                driver.wait(timeout=30)

                self.assertNotEqual(0, driver.returncode)
                self.assertEqual([], [pid for pid in family if alive(pid)])
                results = [json.loads(path.read_text())
                           for path in (self.run_path / "evidence").glob("doctor-*/result.json")]
                self.assertEqual([("KeyboardInterrupt", True)],
                                 [(row["failure_category"], row["cleanup_confirmed"]) for row in results])
                self.assertFalse((self.run_path / "busy").exists())
                self.assertFalse((self.run_path / "scratch").exists())
                self.assertEqual(0, self.driver("cleanup", self.run_path).returncode)

    def test_a_busy_run_belongs_to_its_live_driver(self):
        """Job: contract: verify-dydo SKILL.md Cleanup, a busy run belongs to the live driver; its lock and scratch stay"""
        driver, family = self.running_doctor()

        outcome = self.driver("cleanup", self.run_path)

        self.assertNotEqual(0, outcome.returncode)
        self.assertIsNone(driver.poll())
        self.assertEqual(family, [pid for pid in family if alive(pid)])
        self.assertEqual(str(driver.pid), (self.run_path / "busy").read_text())
        self.assertTrue((self.run_path / "scratch/project/file.txt").exists())
        driver.terminate()
        driver.wait(timeout=30)

    def test_a_killed_drivers_run_is_free_once_its_child_is_gone(self):
        """Job: trap: DYD-4469 point 2, a dead driver's `busy` file blocked cleanup for good; its live child still must"""
        driver, family = self.running_doctor()
        driver.kill()
        driver.wait(timeout=30)

        early = self.driver("cleanup", self.run_path)

        self.assertNotEqual(0, early.returncode)
        self.assertIn(str(family[0]), early.stderr)
        self.assertTrue((self.run_path / "scratch/project/file.txt").exists(), "scratch went while a child ran in it")

        os.killpg(family[0], signal.SIGKILL)  # the group the driver made for this case's own stand-in
        self.until(lambda: not any(alive(pid) for pid in family), "the stand-in's group did not end")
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
        self.dotnet(self.family(then=""))
        script = self.fixture.scratch / "owner.py"
        script.write_text("import os, sys\nfrom pathlib import Path\n"
                          f"sys.path.insert(0, {str(SCRIPTS)!r})\nfrom posix_owner import posix_owned\n"
                          "posix_owned(['dotnet'], cwd='.', env=dict(os.environ), input='', "
                          "output=Path(sys.argv[1]), timeout=2)\n")
        output = self.fixture.scratch / "owned"

        outcome = subprocess.run([sys.executable, str(script), str(output)], cwd=self.fixture.scratch, env=self.env,
                                 capture_output=True, text=True, timeout=60)

        self.assertIn("TimeoutExpired", outcome.stderr)
        self.assertEqual([], [int(pid) for pid in self.log.read_text().split() if alive(int(pid))])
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
