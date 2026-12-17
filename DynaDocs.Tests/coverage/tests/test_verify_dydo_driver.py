"""verify-dydo's driver, control_dydo.py, at its command line: what cleanup and doctor leave on disk.

The driver and its helpers are copied into a throwaway Git repository at their own relative paths,
so the checkout it owns is that repository, and its runs live under the case's own TMPDIR. A run is
laid out the way `launch` allocates one; no case builds a candidate.

Spec: skills/engineering/verify-dydo/SKILL.md, Doctor and Cleanup, and its launch paragraph
("Unconfirmed process cleanup retains scratch"; "A linked path causes refusal, not recursive
deletion"). Windows is not tested (Balazs, 16 Dec)."""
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

    def test_doctor_on_a_changed_candidate_refuses_before_the_candidate_runs(self):
        """Job: contract: verify-dydo SKILL.md Doctor, editing or committing the candidate invalidates the run before the candidate CLI runs"""
        stale = {"head": "0" * 40, "diff_sha256": "", "untracked": {}}
        (self.run_path / "scratch/project/.git").mkdir()
        (self.run_path / "state.json").write_text(json.dumps({"phase": "ready", "candidate": stale, "build": {}, "fixture": {}}))

        outcome = self.driver("doctor", self.run_path)

        self.assertNotEqual(0, outcome.returncode)
        receipts = [json.loads(path.read_text()) for path in (self.run_path / "evidence").rglob("*.json")]
        self.assertFalse([row for row in receipts if row.get("argv", [""])[0] == "dotnet"], "the driver ran the candidate for a stale run")
        self.assertTrue(list((self.run_path / "evidence").glob("failure-*.json")))
        self.assertFalse((self.run_path / "scratch").exists())


if __name__ == "__main__":
    unittest.main()
