"""A test row derived from its stack's coverage run under --force-run, and the facade's derived
example copy.

Spec: dydo/reference/coverage-tools-results.md (Row states, the derived test row),
dydo/reference/coverage-tools-running.md (Operations) and dydo/guides/testing-facade.md (Stable
grammar; Manifest and adaptation, the derived copy). Every expected value is the spec's."""
import json
from pathlib import Path
import shutil
import subprocess
import sys
import unittest

from facade_fixture import COVERAGE, RUNNER_FILES, FacadeRepository, clean_environment

VERDICT = {"exit": ["collectors", "suite", "facts", "suite_exit"],
           "failure": ["collectors", "suite", "findings", {"gate": "functional"}]}


def report(suite_exit, findings):
    return {"collectors": {"suite": {"facts": {"suite_exit": suite_exit}, "findings": findings}}}


class SuiteVerdictTests(unittest.TestCase):
    def setUp(self):
        self.facade = FacadeRepository(self)
        coverage = FacadeRepository.row("one-coverage")
        coverage["suiteVerdict"] = VERDICT
        self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": [self.facade.stack("one", coverage=coverage)]})
        self.facade.refresh("one-static")
        self.artifact = self.facade.repo / "results/adapters/one-coverage.json"

    def coverage_writes(self, value):
        text = value if isinstance(value, str) else json.dumps(value)
        self.facade.actions("one-coverage", {"path": self.artifact, "text": text})

    def rows(self, outcome):
        return {row["capability"]: row for row in outcome.result["results"]}

    def test_force_run_takes_the_test_verdict_from_the_one_coverage_run(self):
        """Job: contract: coverage-tools-results.md Row states, a derived test row launches nothing and passes on suite exit 0 with no functional finding, or fails on a finding"""
        failing = {"gate": "functional", "failingTestsSummary": "2 failed", "failingTests": ["A.b", "C.d"]}
        cases = [(report(0, []), "passed", 0), (report(0, [{"gate": "complexity"}]), "passed", 0),
                 (report(1, [failing]), "failed", 1), (report(0, [failing]), "failed", 1)]
        for value, state, code in cases:
            with self.subTest(report=value):
                self.facade.log.unlink(missing_ok=True)
                self.coverage_writes(value)
                self.facade.mode("one-coverage", f"exit:{code}")

                outcome = self.facade.run("--force-run")

                test = self.rows(outcome)["test"]
                self.assertEqual((state, code, []), (test["state"], test["resultExit"], test["argv"]), outcome)
                self.assertEqual(["one-coverage", "one-static"], sorted(launch["label"] for launch in self.facade.launches()), outcome)
                self.assertIn("results/adapters/one-coverage.json", test["reason"])
                if state == "failed":
                    self.assertIn("A.b, C.d", test["reason"])

    def test_a_verdict_the_report_does_not_establish_is_invalid(self):
        """Job: contract: coverage-tools-results.md Row states, an unestablished verdict is invalid 2 with a reason naming the coverage report"""
        no_findings = {"collectors": {"suite": {"facts": {"suite_exit": 0}}}}
        cases = [("not json", 0), ({"collectors": {}}, 0), (report("0", []), 0), (report(0, None), 0),
                 (report(0, ["text"]), 0), (report(0, "x"), 0), (no_findings, 0), (report(3, []), 1),
                 (report("1", [{"gate": "functional"}]), 1)]
        for value, code in cases:
            with self.subTest(report=value):
                self.coverage_writes(value)
                self.facade.mode("one-coverage", f"exit:{code}")

                outcome = self.facade.run("--force-run")

                test = self.rows(outcome)["test"]
                self.assertEqual(("invalid", 2), (test["state"], test["resultExit"]), outcome)
                self.assertIn("suite verdict not established", test["reason"])
                self.assertEqual(2, outcome.code)

    def test_a_coverage_row_that_was_interrupted_or_never_ran_leaves_the_test_row_interrupted(self):
        """Job: contract: coverage-tools-results.md Row states, the derived row is interrupted 130 when the coverage row never ran"""
        self.facade.mode("one-static", "ignore")

        outcome = self.facade.run("--force-run", factor=1000, timeout=60)

        test = self.rows(outcome)["test"]
        self.assertEqual(130, outcome.code, outcome)
        self.assertEqual(("interrupted", 130), (test["state"], test["resultExit"]))
        self.assertIn("coverage", test["reason"])
        self.assertNotIn("one-coverage", [launch["label"] for launch in self.facade.launches()])

    def test_without_force_run_the_test_row_runs_its_own_suite(self):
        """Job: contract: testing-facade.md Stable grammar, only --force-run derives the test row; test and all launch it"""
        for arguments in (("all",), ("test", "--stack", "one")):
            with self.subTest(arguments=arguments):
                self.facade.log.unlink(missing_ok=True)

                outcome = self.facade.run(*arguments)

                self.assertEqual(0, outcome.code, outcome)
                self.assertEqual(["one-test"], [launch["label"] for launch in self.facade.launches()])

    def test_a_direct_test_run_must_refresh_its_required_report(self):
        """Job: trap: DYD-5493 a test adapter exited zero without producing its required JUnit report"""
        test = FacadeRepository.row("one-test")
        test["artifacts"] = [{"path": "junit.xml", "required": True}]
        self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": [self.facade.stack("one", test=test)]})
        report_path = self.facade.repo / "junit.xml"

        missing = self.facade.run("all")
        report_path.write_text("<testsuite/>")
        stale = self.facade.run("test", "--stack", "one")
        self.facade.actions("one-test", {"path": report_path, "text": '<testsuite tests="1"/>'})
        fresh = self.facade.run("all")

        for outcome in (missing, stale):
            row = outcome.result["results"][0]
            self.assertEqual(("invalid", 2, 0), (row["state"], outcome.code, row["childExit"]), outcome)
            self.assertIn("junit.xml", row["reason"])
        self.assertEqual(("passed", 0), (fresh.result["results"][0]["state"], fresh.code), fresh)

    def test_a_suite_verdict_needs_one_required_artifact_and_a_coverage_row(self):
        """Job: contract: testing-facade.md Manifest and adaptation, suiteVerdict is valid only on a configured coverage row with its one required report"""
        two = FacadeRepository.row("one-coverage")
        two["artifacts"].append({"path": "results/other.json", "required": True})
        on_static = {**FacadeRepository.row("one-static"), "suiteVerdict": VERDICT}
        cases = [{"coverage": {**two, "suiteVerdict": VERDICT}}, {"static": on_static},
                 {"coverage": {**FacadeRepository.row("one-coverage"), "suiteVerdict": {"exit": [], "failure": VERDICT["failure"]}}},
                 {"coverage": {**FacadeRepository.row("one-coverage"), "suiteVerdict": {"exit": VERDICT["exit"], "failure": ["findings"]}}}]
        for capabilities in cases:
            with self.subTest(capabilities=list(capabilities)):
                self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": [self.facade.stack("one", **capabilities)]})

                outcome = self.facade.run("capabilities")

                self.assertEqual(2, outcome.code, outcome)


class ExampleSyncTests(unittest.TestCase):
    """sync_testing_example.py, copied with a canonical runner into a scratch tree, so the repository's
    own derived example is neither read nor written."""

    def setUp(self):
        self.facade = FacadeRepository(self)
        self.tools = self.facade.scratch / "sync"
        self.tools.mkdir()
        shutil.copy2(COVERAGE / "sync_testing_example.py", self.tools / "sync_testing_example.py")
        for name in RUNNER_FILES:
            (self.tools / name).write_bytes(name.encode() + b"\r\nrunner\n")
        self.target = self.facade.scratch / "reference/example"

    def sync(self, *arguments):
        command = [sys.executable, "-I", str(self.tools / "sync_testing_example.py"), "--source", str(self.tools),
                   "--target", str(self.target), *arguments]
        return subprocess.run(command, capture_output=True, text=True, timeout=60,
                              env=clean_environment(self.facade.scratch, self.facade.bin))

    def test_check_exits_2_until_the_example_carries_the_canonical_bytes(self):
        """Job: contract: testing-facade.md Manifest and adaptation, --check exits 2 when any file of the example differs, in line endings too, or is missing; a sync writes the canonical bytes, after which --check exits 0"""
        missing = self.sync("--check")
        written = self.sync()
        (self.target / RUNNER_FILES[-1]).write_bytes(RUNNER_FILES[-1].encode() + b"\nrunner\n")
        differs = self.sync("--check")
        repaired = self.sync()
        matches = self.sync("--check")

        self.assertEqual((2, 0, 2, 0, 0), (missing.returncode, written.returncode, differs.returncode, repaired.returncode, matches.returncode))
        self.assertEqual({name: name.encode() + b"\r\nrunner\n" for name in RUNNER_FILES},
                         {path.name: path.read_bytes() for path in self.target.iterdir()})

    def test_the_repository_example_is_the_canonical_runner(self):
        """Job: contract: testing-facade.md Manifest and adaptation, dydo/reference/code-check-example holds the derived copy of the canonical runner, a manifest and a .gitignore, nothing else, and starts there as it stands"""
        example = Path(COVERAGE).parents[1] / "dydo/reference/code-check-example"
        started = subprocess.run([sys.executable, "-B", str(example / "code_check.py"), "capabilities"],
                                 capture_output=True, text=True, timeout=60)

        self.assertEqual({*RUNNER_FILES, "code_check.json", ".gitignore"}, {path.name for path in example.iterdir()} - {"__pycache__"})
        for name in RUNNER_FILES:
            self.assertEqual((COVERAGE / name).read_bytes(), (example / name).read_bytes(), name)
        self.assertNotIn("Traceback", started.stderr)
        self.assertIn("test: ", started.stdout)


if __name__ == "__main__":
    unittest.main()
