"""The split runner started as a real script, the ways a project's settings or CI may start it.

Spec: dydo/guides/testing-facade.md (Stable grammar, for the exits; Manifest and adaptation, for the files)."""
import shutil
import subprocess
import sys
import unittest

from facade_fixture import COVERAGE, FacadeRepository


@unittest.skipIf(sys.platform == "win32", "the fixture's stand-ins are POSIX scripts; Windows is not tested (16 Dec ruling)")
class RunnerStartTests(unittest.TestCase):
    def setUp(self):
        self.facade = FacadeRepository(self)
        self.tools = self.facade.repo / "tools"
        shutil.copy2(COVERAGE / "gap_check.py", self.tools / "gap_check.py")
        # The fixture turns bytecode off for every case, which would hide what a plain start leaves behind.
        del self.facade.environment["PYTHONDONTWRITEBYTECODE"]

    def start(self, name, *flags, **environment):
        return subprocess.run([sys.executable, *flags, str(self.tools / name), "capabilities"], cwd=self.facade.repo,
                              env={**self.facade.environment, **environment}, capture_output=True, text=True, timeout=60)

    def test_it_starts_however_python_was_told_to_find_modules_and_leaves_the_tree_clean(self):
        """Job: trap: DYD-4182, split into modules, the runner exited 1 under python -I, -P or PYTHONSAFEPATH, and wrote bytecode beside itself that made a clean tree dirty"""
        for name in ("code_check.py", "gap_check.py"):
            for flags, environment in (((), {}), (("-I",), {}), (("-P",), {}), ((), {"PYTHONSAFEPATH": "1"})):
                with self.subTest(name=name, flags=flags, environment=environment):
                    started = self.start(name, *flags, **environment)

                    self.assertEqual(0, started.returncode, started.stderr)
                    self.assertFalse((self.tools / "__pycache__").exists(), "bytecode was written beside the runner")

    def test_a_runner_with_a_module_missing_exits_2_and_says_so(self):
        """Job: contract: testing-facade.md Stable grammar, missing work exits 2: a runner copied without one of its modules never exits 1, the code of a measured failure"""
        (self.tools / "code_check_memory.py").unlink()

        started = self.start("code_check.py")

        self.assertEqual(2, started.returncode, started.stderr)
        self.assertIn("Incomplete runner: No module named 'code_check_memory'", started.stderr)


if __name__ == "__main__":
    unittest.main()
