"""The facade fixture keeps every write inside its case's scratch folder, whatever the folder is called.

These rows test the fixture, not the facade: a fixture that can write beside its scratch folder is a
blocker under DYD-1781's bar. Round 1 of review (DYD-3413) found that a stand-in parsed `path=text`
from one string, so a temp folder named `area=one` sent a write to its sibling `area`."""
from itertools import count
from pathlib import Path
import signal
import subprocess
import sys
import tempfile
import time
import unittest
from unittest.mock import patch

from facade_fixture import FacadeRepository, alive, fixture_parent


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
