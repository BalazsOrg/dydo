"""The split runner started as a real script, the ways a project's settings or CI may start it.

Spec: dydo/guides/testing-facade.md (Stable grammar, for the exits; Manifest and adaptation, for the files)."""
import shutil
import subprocess
import sys
import unittest

from facade_fixture import COVERAGE, FacadeRepository, git


EXAMPLE = COVERAGE.parents[1] / "dydo/reference/code-check-example"


@unittest.skipIf(sys.platform == "win32", "the fixture's stand-ins are POSIX scripts; Windows is not tested (16 Dec ruling)")
class RunnerStartTests(unittest.TestCase):
    def setUp(self):
        self.facade = FacadeRepository(self)
        self.tools = self.facade.repo / "tools"
        shutil.copy2(COVERAGE / "gap_check.py", self.tools / "gap_check.py")

    def start(self, name, *flags, **environment):
        return subprocess.run([sys.executable, *flags, str(self.tools / name), "capabilities"], cwd=self.facade.repo,
                              env={**self.facade.environment, **environment}, capture_output=True, text=True, timeout=60)

    def test_it_starts_however_python_was_told_to_find_modules(self):
        """Job: trap: DYD-4182, split into modules, the runner exited 1 under python -I, -P or PYTHONSAFEPATH"""
        for name in ("code_check.py", "gap_check.py"):
            for flags, environment in (((), {}), (("-I",), {}), (("-P",), {}), ((), {"PYTHONSAFEPATH": "1"})):
                with self.subTest(name=name, flags=flags, environment=environment):
                    started = self.start(name, *flags, **environment)

                    self.assertEqual(0, started.returncode, started.stderr)

    def test_the_example_folder_copied_whole_leaves_a_clean_tree_clean(self):
        """Job: trap: DYD-4182, split into modules, the runner left bytecode beside itself, so a clean commit was recorded as dirty"""
        shutil.copytree(EXAMPLE, self.facade.repo / "checks", ignore=shutil.ignore_patterns("__pycache__"))
        git(self.facade.repo, "add", ".", environment=self.facade.environment)
        git(self.facade.repo, "commit", "--quiet", "-m", "copied", environment=self.facade.environment)
        # The fixture turns bytecode off for every case, which would hide what a plain start leaves behind.
        del self.facade.environment["PYTHONDONTWRITEBYTECODE"]

        self.start("../checks/code_check.py")
        status = subprocess.run(["git", "status", "--porcelain"], cwd=self.facade.repo, env=self.facade.environment,
                                capture_output=True, text=True, timeout=60, check=True)

        self.assertTrue((self.facade.repo / "checks/__pycache__").is_dir(), "the start wrote no bytecode, so this shows nothing")
        self.assertEqual("", status.stdout)

    def test_the_results_of_a_run_make_the_next_one_dirty_only_when_git_sees_them(self):
        """Job: contract: testing-facade.md Manifest and adaptation, with the results folder in the root's .gitignore only an edit makes a run dirty"""
        for ignored, second in (("/results/\n", False), ("", True)):
            with self.subTest(ignored=ignored):
                facade = FacadeRepository(self)
                (facade.repo / ".gitignore").write_text(ignored, encoding="utf-8")
                git(facade.repo, "add", ".", environment=facade.environment)
                git(facade.repo, "commit", "--quiet", "-m", "adopted", environment=facade.environment)

                runs = [facade.run("test", "--stack", "one").result["candidate"]["dirty"] for _ in range(2)]
                child = facade.repo / "tools/child.py"
                child.write_text(child.read_text(encoding="utf-8") + "# edited\n", encoding="utf-8")

                self.assertEqual([False, second], runs)
                self.assertTrue(facade.run("test", "--stack", "one").result["candidate"]["dirty"])

    def test_a_runner_with_a_module_missing_exits_2_and_says_so(self):
        """Job: contract: testing-facade.md Stable grammar, missing work exits 2: a runner copied without one of its modules never exits 1, the code of a measured failure"""
        (self.tools / "code_check_memory.py").unlink()

        started = self.start("code_check.py")

        self.assertEqual(2, started.returncode, started.stderr)
        self.assertIn("Incomplete runner: No module named 'code_check_memory'", started.stderr)


if __name__ == "__main__":
    unittest.main()
