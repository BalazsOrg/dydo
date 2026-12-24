"""The facade fixture keeps every write inside its case's scratch folder, whatever the folder is called.

These rows test the fixture, not the facade: a fixture that can write beside its scratch folder is a
blocker under DYD-1781's bar. Round 1 of review (DYD-3413) found that a stand-in parsed `path=text`
from one string, so a temp folder named `area=one` sent a write to its sibling `area`."""
import errno
from itertools import count
import os
from pathlib import Path
import select
import signal
import subprocess
import sys
import tempfile
import time
import unittest
from unittest.mock import patch

from facade_fixture import FacadeRepository, alive, fixture_parent


EXIT_AFTER_SPAWN = """import os, subprocess, sys
spawn = subprocess.Popen.__init__.__code__
def interrupt(frame, event, result):
    if event == "return" and frame.f_code is spawn:
        child = frame.f_locals["self"]
        if child.args[:2] == [sys.executable, os.environ["INTERRUPT_LAUNCH"]] and child.pid:
            os._exit(77)
sys.setprofile(interrupt)
"""

FAIL_PUBLICATION = """import os, sys
launcher = os.getpid()
def fail_write(event, args):
    if event == "open" and os.getpid() != launcher and args[2] & os.O_CREAT:
        os.mkdir(os.path.join(os.environ["CHILD_SCRATCH"], "write-failed"))
        raise OSError("simulated publication failure")
def arm(event, args):
    if event == "subprocess.Popen" and args[1][:2] == [sys.executable, os.environ["INTERRUPT_LAUNCH"]]:
        sys.addaudithook(fail_write)
sys.addaudithook(arm)
"""

WATCHED_CHILD = """import os, signal
from pathlib import Path
signal.alarm(20)
root = Path(os.environ["CHILD_SCRATCH"])
(root / "watched.pid").write_text(str(os.getpid()))
(root / "watched.ready").touch()
signal.pause()
"""


@unittest.skipUnless(sys.platform == "linux", "a newline is not a legal file-name character on Windows, and Windows is not tested (Balazs, 16 Dec)")
class FacadeFixtureSafetyTests(unittest.TestCase):
    def setUp(self):
        scope = tempfile.TemporaryDirectory(prefix="dydo-fixture-safety-", dir=fixture_parent())
        self.addCleanup(scope.cleanup)
        self.outer = Path(scope.name)

    @staticmethod
    def sentinels(folder, *names):
        for name in names:
            (folder / name).write_text("sentinel")
        return {name: "sentinel" for name in names}

    def test_failed_facade_copy_leaves_only_the_setup_error(self):
        """Job: trap: DYD-3604, a failed copy before child registration added a second error during cleanup"""
        launch = self.enterContext(patch.object(subprocess, "Popen"))
        self.addCleanup(launch.assert_not_called)
        self.addCleanup(lambda: self.assertEqual([], list(self.outer.iterdir())))

        failure = OSError("copy failed")
        with patch("shutil.copy2", side_effect=failure), self.assertRaises(OSError) as caught:
            FacadeRepository(self, parent=self.outer)
        self.assertIs(failure, caught.exception)

    def test_unavailable_pidfd_cleanup_prevents_facade_launch(self):
        """Job: trap: DYD-3588, finding out at teardown that the kernel cannot stop or monitor a stand-in can strand it"""
        self.addCleanup(lambda: self.assertEqual([], list(self.outer.iterdir())))
        facade = FacadeRepository(self, parent=self.outer)
        launch = self.enterContext(patch.object(subprocess, "Popen", side_effect=AssertionError("attempted launch")))
        self.enterContext(patch.object(signal, "pidfd_send_signal", create=True))

        for facility, error in (("os.pidfd_open", errno.ENOSYS),
                                ("os.pidfd_open", errno.EPERM),
                                ("signal.pidfd_send_signal", errno.EPERM),
                                ("selectors.DefaultSelector.register", errno.EPERM),
                                ("selectors.DefaultSelector.select", errno.EPERM)):
            with self.subTest(facility=facility, error=error):
                failure = OSError(error, facility)
                with patch(facility, side_effect=failure, create=True), self.assertRaises(OSError) as caught:
                    facade.run("all", wait=False)
                self.assertIs(failure, caught.exception)
                launch.assert_not_called()

    def test_selector_denial_before_first_launch_leaves_only_the_original_error(self):
        """Job: trap: DYD-3654, persistent selector denial caused another error during automatic cleanup"""
        self.addCleanup(lambda: self.assertEqual([], list(self.outer.iterdir())))
        failure = PermissionError("selector denied")
        denial = patch("selectors.DefaultSelector", side_effect=failure)
        launch = patch.object(subprocess, "Popen", side_effect=AssertionError("attempted launch"))
        self.addCleanup(launch.stop)
        self.addCleanup(denial.stop)
        facade = FacadeRepository(self, parent=self.outer)
        launch.start()
        denial.start()

        with self.assertRaises(PermissionError) as caught:
            facade.run("all", wait=False)
        self.assertIs(failure, caught.exception)

    def test_refused_launch_cannot_hide_cleanup_failure_for_an_earlier_start(self):
        """Job: trap: DYD-3654, even an interrupted spawn or a registry entry alone can leave work to clean up"""
        for start in ("previous", "interrupted", "registered"):
            with self.subTest(start=start):
                facade = FacadeRepository(self, parent=self.outer)
                with patch.object(subprocess, "Popen") as launch, patch.object(signal, "pidfd_send_signal"):
                    if start == "registered":
                        (facade.registry / str(sys.maxsize)).touch()
                    elif start == "interrupted":
                        launch.side_effect = InterruptedError("spawn interrupted")
                        with self.assertRaises(InterruptedError):
                            facade.run("all", wait=False)
                    else:
                        launch.return_value.pid = sys.maxsize
                        facade.run("all", wait=False)

                    launch.side_effect = AssertionError("attempted another launch")
                    with patch("selectors.DefaultSelector", side_effect=PermissionError("selector denied")):
                        with self.assertRaises(PermissionError):
                            facade.run("all", wait=False)
                        with self.assertRaises(PermissionError):
                            facade.end_owned()

    def test_other_posix_hosts_can_set_up_but_skip_facade_launch(self):
        """Job: trap: DYD-3655, non-Linux POSIX tests reached Linux-only pidfd calls even for help"""
        self.enterContext(patch.object(sys, "platform", "darwin"))
        self.enterContext(patch.object(subprocess, "run"))
        launch = self.enterContext(patch.object(subprocess, "Popen", side_effect=AssertionError("attempted launch")))
        self.enterContext(patch.object(os, "pidfd_open", side_effect=AssertionError("Linux pidfd required")))
        self.addCleanup(lambda: self.assertEqual([], list(self.outer.iterdir())))
        try:
            facade = FacadeRepository(self, parent=self.outer)
        except unittest.SkipTest as error:
            self.fail(f"setup-only consumer was skipped: {error}")
        self.assertTrue((facade.repo / "tools/gap_check.json").is_file())
        with self.assertRaisesRegex(unittest.SkipTest, "Linux"):
            facade.run("--help")
        launch.assert_not_called()

    def test_a_scratch_folder_named_with_equals_or_newline_keeps_its_siblings(self):
        """Job: trap: DYD-3413 B1, a stand-in told to refresh an artifact under a folder named with '=' or a newline writes there and nowhere beside it"""
        for index, parent_name in enumerate(("area=one", "area\none", "area=one\ntwo=three")):
            with self.subTest(parent=parent_name):
                case = self.outer / f"case-{index}"
                case.mkdir()
                expected = self.sentinels(case, "area", "one", "area=one.txt")
                parent = case / parent_name
                parent.mkdir()
                facade = FacadeRepository(self, parent=parent)
                facade.refresh("one-static")

                outcome = facade.run("gate", "static")

                self.assertEqual(0, outcome.code, outcome)
                self.assertEqual(expected, {name: (case / name).read_text() for name in expected})
                self.assertEqual(sorted([*expected, parent_name]), sorted(path.name for path in case.iterdir()))
                self.assertTrue((facade.repo / "results/adapters/one-static.json").is_file())

    def test_teardown_ends_a_hung_facade_and_every_process_it_started_within_its_bound(self):
        """Job: trap: DYD-3417, a case that stops mid-run leaves no survivor: teardown ends the facade, the stand-in leader in its own session and that leader's group member, within its bound"""
        facade = FacadeRepository(self, parent=self.outer)
        facade.refresh("one-static")
        facade.mode("one-static", "ignore")
        facade.environment["CHILD_ONE-STATIC_MEMBER"] = "1"
        process = facade.run("gate", "static", wait=False)
        facade.await_file(facade.scratch / "one-static.member.pid")
        pids = [process.pid, facade.launches()[0]["pid"], int((facade.scratch / "one-static.member.pid").read_text())]

        started = time.monotonic()
        facade.end_owned()
        elapsed = time.monotonic() - started

        survivors = [pid for pid in pids if alive(pid)]
        self.assertEqual([], survivors, "teardown left a process of the case running")
        self.assertLess(elapsed, 30)

    def test_teardown_fails_if_a_detached_member_is_still_running_at_the_deadline(self):
        """Job: trap: DYD-3417, closing the facade's pipes does not prove a detached member has exited"""
        facade = FacadeRepository(self, parent=self.outer)
        facade.environment["CHILD_ONE-TEST_MEMBER"] = "1"
        outcome = facade.run("all")
        self.assertEqual(0, outcome.code, outcome)
        member = int((facade.scratch / "one-test.member.pid").read_text())
        self.assertTrue(alive(member), f"detached member {member} exited before teardown")

        with patch.object(signal, "SIGKILL", 0), patch.object(time, "monotonic", side_effect=count(step=30)):
            with self.assertRaisesRegex(TimeoutError, str(member)):
                facade.end_owned()

    def test_timeout_ends_the_adapter_holding_the_pipes_and_still_fails_the_run(self):
        """Job: trap: DYD-3417, an adapter holding both pipes open must not swallow a facade timeout or survive it"""
        facade = FacadeRepository(self, parent=self.outer)
        facade.mode("one-test", "ignore")
        process = facade.run("all", wait=False)
        facade.await_file(facade.scratch / "one-test.started")
        adapter = facade.launches()[0]["pid"]

        started = time.monotonic()
        with self.assertRaises(subprocess.TimeoutExpired):
            facade.finish(process, timeout=0)

        self.assertEqual((False, False), (alive(process.pid), alive(adapter)), "facade or adapter survived timeout")
        self.assertLess(time.monotonic() - started, 30)

    def test_teardown_cannot_signal_a_replacement_at_the_same_number(self):
        """Job: trap: DYD-3590, a session leader's number can be recycled between ownership check and delivery"""
        replacements = []

        def deliver_by_number(number, sig):
            if sig:
                replacements.append((number, sig))
                os.write(release, b"x")

        self.enterContext(patch.object(os, "killpg", deliver_by_number))
        self.enterContext(patch.object(os, "kill", deliver_by_number))
        facade = FacadeRepository(self, parent=self.outer)
        process, release = self.paused_adapter(facade)
        adapter = int((facade.scratch / "adapter.pid").read_text())

        facade.end_owned()

        self.assertEqual([], replacements, "a signal reached the replacement at delivery")
        self.assertEqual(-signal.SIGKILL, process.returncode)
        self.assertFalse(alive(adapter), "verified adapter survived teardown")

    def paused_adapter(self, facade):
        gate = facade.scratch / "gate"
        os.mkfifo(gate)
        release = os.open(gate, os.O_RDWR | os.O_NONBLOCK)
        self.addCleanup(os.close, release)
        child = facade.repo / "tools/child.py"
        child.write_text("""import os, signal
from pathlib import Path
signal.alarm(20)
root = Path(os.environ["CHILD_SCRATCH"])
(root / "adapter.pid").write_text(str(os.getpid()))
with (root / "gate").open("rb", buffering=0) as gate:
    (root / "paused").touch()
    gate.read(1)
""" + child.read_text())
        process = facade.run("all", wait=False)
        facade.await_file(facade.scratch / "paused", seconds=5)
        return process, release

    def test_one_teardown_ends_a_member_published_while_its_launcher_exits(self):
        """Job: trap: DYD-3590, a detached member can first appear during teardown and outlive both launchers"""
        facade = FacadeRepository(self, parent=self.outer)
        facade.environment["CHILD_ONE-TEST_MEMBER"] = "1"
        process, release = self.paused_adapter(facade)
        member = facade.scratch / "one-test.member.pid"
        real_open = os.pidfd_open

        def finish_launch(pid):
            handle = real_open(pid)
            if pid == process.pid:
                try:
                    self.assertFalse(member.exists())
                    os.write(release, b"x")
                    self.assertTrue(select.select([handle], [], [], 5)[0], "facade failed to finish the launch")
                except BaseException:
                    os.close(handle)
                    raise
            return handle

        with patch.object(os, "pidfd_open", finish_launch):
            facade.end_owned()

        self.assertFalse(alive(int(member.read_text())), "end_owned returned with the late member alive")
        self.assertEqual(0, process.returncode)

    def test_one_teardown_ends_a_pipe_holder_before_it_can_log_its_pid(self):
        """Job: trap: DYD-3590, waiting for pipe EOF before finding an unlogged adapter strands it until timeout"""
        facade = FacadeRepository(self, parent=self.outer)
        process, release = self.paused_adapter(facade)
        adapter = int((facade.scratch / "adapter.pid").read_text())
        self.assertEqual([], facade.launches())
        try:
            facade.end_owned()
            self.assertFalse(alive(adapter), "unlogged pipe holder survived teardown")
            self.assertTrue(process.stdout.closed and process.stderr.closed)
        finally:
            os.write(release, b"x")

    def watch_child(self, facade):
        facade.await_file(facade.scratch / "watched.ready", seconds=5)
        pid = int((facade.scratch / "watched.pid").read_text())
        marker = b"CHILD_SCRATCH=" + os.fsencode(facade.scratch)
        environment = Path(f"/proc/{pid}/environ")
        self.assertIn(marker, environment.read_bytes().split(b"\0"))
        handle = os.pidfd_open(pid)
        self.addCleanup(os.close, handle)
        self.assertIn(marker, environment.read_bytes().split(b"\0"))
        self.addCleanup(self.end_watched_child, handle)
        self.assertFalse(select.select([handle], [], [], 0)[0], "child exited before cleanup")
        return handle

    def end_watched_child(self, handle):
        if not select.select([handle], [], [], 0)[0]:
            try:
                signal.pidfd_send_signal(handle, signal.SIGKILL)
            except ProcessLookupError:
                pass
        self.assertTrue(select.select([handle], [], [], 3)[0], "independent cleanup could not confirm exit")

    def test_teardown_owns_the_child_even_if_its_launcher_dies_as_spawn_returns(self):
        """Job: trap: DYD-3606, a launcher can die after spawning a pipe holder or detached member before logging it"""
        for target in ("tools/child.py", "-c"):
            with self.subTest(launch=target):
                facade = FacadeRepository(self, parent=self.outer)
                (facade.scratch / "sitecustomize.py").write_text(EXIT_AFTER_SPAWN)
                facade.environment.update(PYTHONPATH=str(facade.scratch), INTERRUPT_LAUNCH=target)
                if target == "-c":
                    facade.environment["CHILD_ONE-TEST_MEMBER"] = "1"
                    facade.environment["CHILD_MEMBER_CODE"] = WATCHED_CHILD
                    outcome = facade.run("all", timeout=5)
                    self.assertEqual(77, outcome.result["results"][0]["childExit"], outcome)
                else:
                    (facade.repo / "tools/child.py").write_text(WATCHED_CHILD)
                    process = facade.run("all", wait=False)
                    self.assertEqual(77, process.wait(timeout=5))

                handle = self.watch_child(facade)
                for attempt in (1, 2):
                    facade.end_owned()
                    self.assertTrue(select.select([handle], [], [], 0)[0], f"cleanup {attempt} left the child running")

    def test_a_child_cannot_run_when_publication_fails(self):
        """Job: trap: DYD-3606, a failed ownership write must prevent an untracked adapter or member from running"""
        for target in ("tools/child.py", "-c"):
            with self.subTest(launch=target):
                facade = FacadeRepository(self, parent=self.outer)
                (facade.scratch / "sitecustomize.py").write_text(FAIL_PUBLICATION)
                facade.environment.update(PYTHONPATH=str(facade.scratch), INTERRUPT_LAUNCH=target)
                ran = facade.scratch / "untracked"
                probe = f"from pathlib import Path\nPath({str(ran)!r}).touch()\n"
                if target == "-c":
                    facade.environment["CHILD_ONE-TEST_MEMBER"] = "1"
                    facade.environment["CHILD_MEMBER_CODE"] = probe + "import sys\nPath(sys.argv[1]).touch()"
                else:
                    (facade.repo / "tools/child.py").write_text(probe)

                outcome = facade.run("all", timeout=5)

                self.assertFalse(ran.exists(), "an unregistered child executed")
                self.assertTrue((facade.scratch / "write-failed").is_dir(), "publication fault was not reached")
                self.assertNotEqual(0, outcome.code, outcome)
                facade.end_owned()
                facade.end_owned()

    def test_a_stand_in_refuses_a_write_outside_its_scratch_folder(self):
        """Job: trap: DYD-3413 B1, a stand-in refuses a file action whose path leaves the case's scratch folder, and the target stays untouched"""
        expected = self.sentinels(self.outer, "outside.json")
        facade = FacadeRepository(self, parent=self.outer)
        facade.actions("one-static", {"path": self.outer / "outside.json", "text": "overwritten"})

        outcome = facade.run("gate", "static")

        self.assertNotEqual(0, outcome.code, outcome)
        self.assertEqual("sentinel", (self.outer / "outside.json").read_text())
        self.assertEqual(expected, {"outside.json": (self.outer / "outside.json").read_text()})


if __name__ == "__main__":
    unittest.main()
