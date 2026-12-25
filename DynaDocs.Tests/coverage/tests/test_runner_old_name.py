"""gap_check.py, the runner's old name, run beside code_check.py on the same scratch repository.

Spec: dydo/guides/testing-facade.md (Manifest and adaptation): through 4.0.0 the old name is the same run."""
import os
import re
import shutil
import signal
import sys
import unittest

from facade_fixture import COVERAGE, FacadeRepository

RUN_ID = re.compile(r"run-\d+-[0-9a-f]{8}")


@unittest.skipIf(sys.platform == "win32", "the fixture's stand-ins are POSIX scripts; Windows is not tested (16 Dec ruling)")
class OldNameTests(unittest.TestCase):
    def setUp(self):
        self.facade = FacadeRepository(self)
        shutil.copy2(COVERAGE / "gap_check.py", self.facade.repo / "tools/gap_check.py")

    def outcome(self, entry, *arguments):
        """What the caller sees, and what the adapters were given."""
        self.facade.log.unlink(missing_ok=True)
        ran = self.facade.run(*arguments, entry=entry)
        launched = [(row["label"], row["argv"], row["cwd"]) for row in self.facade.launches()] if self.facade.log.exists() else []
        return ran.code, RUN_ID.sub("run-ID", ran.stdout), ran.stderr, launched

    def test_the_old_name_passes_arguments_streams_and_exit_status_through(self):
        """Job: contract: testing-facade.md Manifest and adaptation, gap_check.py runs code_check.py with the same arguments, output, error output and exit status"""
        self.facade.mode("one-test", "exit:1")
        cases = {(): 2, ("--help",): 0, ("capabilities",): 0, ("gate", "static", "--stack", "nope"): 2,
                 ("test", "--stack", "one", "--", "a b", "", "--stack", "*"): 1}
        for arguments, code in cases.items():
            with self.subTest(arguments):
                new = self.outcome("code_check", *arguments)

                self.assertEqual(new, self.outcome("gap_check", *arguments))
                self.assertEqual(code, new[0], new)
        self.assertEqual([("one-test", ["a b", "", "--stack", "*"], str(self.facade.repo))], new[3])

    def test_an_interrupt_under_the_old_name_lets_the_adapter_clean_up(self):
        """Job: contract: testing-facade.md Manifest and adaptation, an interrupt sent to gap_check.py reaches the adapter, which cleans up, and the run exits 130"""
        self.facade.refresh("one-static")
        self.facade.mode("one-static", "cleanup:1")
        process = self.facade.run("gate", "static", wait=False, entry="gap_check")
        self.facade.await_file(self.facade.scratch / "one-static.started")

        os.kill(process.pid, signal.SIGINT)
        outcome = self.facade.finish(process)

        self.assertEqual(130, outcome.code, outcome)
        self.assertEqual("cleaned", (self.facade.scratch / "one-static.cleaned").read_text())
        self.assertEqual([("one", "static", "interrupted", 130)], outcome.rows())


if __name__ == "__main__":
    unittest.main()
