"""The shipped manifest, DynaDocs.Tests/coverage/gap_check.json, driven by the facade against stand-ins.

The real facade and the real manifest are copied to their own place in a scratch Git repository.
Every executable the manifest names is a stand-in that logs its argv: `run_tests.py` and
`gate_adapter.py` beside the facade, `node` and `pnpm` on the case's PATH, and one unittest file in
`DynaDocs.Tests/coverage/tests`. The stand-in adapter writes the artifact the row declares. For a
coverage row it writes the report the case gives it, built from the spec's suite-verdict selectors,
so a manifest whose selector differs from the spec cannot pass.

Spec: dydo/reference/coverage-tools-running.md, Declared rows (its table, isolation and mutation),
and dydo/guides/testing-facade.md (the outside-Git root). Every expected value is the spec's table,
never the manifest file's."""
import json
from pathlib import Path
import shutil
import sys
import unittest

from facade_fixture import COVERAGE, FacadeRepository

PY = sys.executable
TOOLS = "DynaDocs.Tests/coverage"
STACKS = ("dotnet", "python", "node", "viewer", "statechart")
# The Declared rows table: each stack's test command, and its suite verdict as (collector, exit fact).
TEST_COMMANDS = {"dotnet": [PY, "-u", f"{TOOLS}/run_tests.py", "--"],
                 "python": [PY, "-m", "unittest", "discover", "-s", f"{TOOLS}/tests", "-p", "test_*.py"],
                 "node": ["node", f"{TOOLS}/node_tests.cjs"],
                 "viewer": ["pnpm", "-C", "viewer", "run", "test"],
                 "statechart": ["pnpm", "-C", "skills/engineering/statechart/scripts", "run", "test"]}
VERDICTS = {"dotnet": ("csharp-coverage", "suite_exit"), "python": ("python-coverage", "child_exit"),
            "node": ("javascript-coverage", "child_exit"), "viewer": ("typescript-coverage", "suite_exit"),
            "statechart": ("typescript-coverage", "suite_exit")}

LOGGER = """#!{python}
import json, os, sys
with open(os.environ["MANIFEST_LOG"], "a", encoding="utf-8") as log:
    log.write(json.dumps({{"tool": {tool!r}, "argv": sys.argv[1:], "cwd": os.getcwd()}}) + "\\n")
"""
ADAPTER = LOGGER + """stack, gate = sys.argv[sys.argv.index("--stack") + 1], sys.argv[sys.argv.index("--gate") + 1]
path = os.path.join("DynaDocs.Tests/coverage/results/adapters", stack + "-" + gate + ".json")
os.makedirs(os.path.dirname(path), exist_ok=True)
with open(path, "w", encoding="utf-8") as report:
    report.write(os.environ.get("REPORT_" + stack.upper(), "{{}}") if gate == "coverage" else "{{}}")
"""
PROBE_TEST = """import json, os, unittest

class ProbeTests(unittest.TestCase):
    def test_probe(self):
        with open(os.environ["MANIFEST_LOG"], "a", encoding="utf-8") as log:
            log.write(json.dumps({"tool": "unittest", "argv": [], "cwd": os.getcwd()}) + "\\n")
"""


def report(stack, suite_exit, failed=False):
    collector, fact = VERDICTS[stack]
    findings = [{"gate": "functional", "failingTestsSummary": "1 failed", "failingTests": ["T"]}] if failed else []
    return json.dumps({"collectors": {collector: {"facts": {fact: suite_exit}, "findings": findings}}})


@unittest.skipUnless(sys.platform == "linux", "Windows is not tested (Balazs, 16 Dec)")
class ShippedManifestTests(unittest.TestCase):
    def setUp(self):
        self.fixture = FacadeRepository(self)
        self.folder = self.fixture.repo / TOOLS
        (self.folder / "tests").mkdir(parents=True)
        for name in ("gap_check.py", "gap_check.json"):
            shutil.copy2(COVERAGE / name, self.folder / name)
        for name, text in (("run_tests.py", LOGGER.format(python=PY, tool="run_tests")),
                           ("gate_adapter.py", ADAPTER.format(python=PY, tool="gate_adapter"))):
            (self.folder / name).write_text(text)
        (self.folder / "tests/test_probe.py").write_text(PROBE_TEST)
        for tool in ("node", "pnpm"):
            (self.fixture.bin / tool).write_text(LOGGER.format(python=PY, tool=tool))
            (self.fixture.bin / tool).chmod(0o755)
        self.log = self.fixture.scratch / "manifest.log"
        self.fixture.environment["MANIFEST_LOG"] = str(self.log)

    def run_facade(self, *arguments):
        self.log.unlink(missing_ok=True)
        return self.fixture.run(*arguments, folder=self.folder)

    def calls(self):
        return [json.loads(line) for line in self.log.read_text().splitlines()] if self.log.exists() else []

    def rows(self, outcome):
        return {(row["stack"], row["capability"]): row for row in outcome.result["results"]}

    def test_all_runs_each_stacks_declared_test_command(self):
        """Job: contract: coverage-tools-running.md Declared rows, the five test rows run the table's commands, the dotnet row through its verified worktree adapter and the rest in place"""
        outcome = self.run_facade("all")

        self.assertEqual(0, outcome.code, outcome)
        rows = self.rows(outcome)
        self.assertEqual([(stack, "test") for stack in STACKS], list(rows))
        for stack in STACKS:
            with self.subTest(stack=stack):
                self.assertEqual(TEST_COMMANDS[stack], rows[(stack, "test")]["argv"])
                isolation = rows[(stack, "test")]["isolation"]
                if stack == "dotnet":
                    self.assertEqual({"requirement": "git-worktree-copy-working-changes",
                                      "evidence": {"state": "verified", "kind": "adapter", "path": f"{TOOLS}/run_tests.py"}}, isolation)
                else:
                    self.assertEqual({"requirement": "in-place", "evidence": {"state": "verified", "kind": "direct"}}, isolation)
        self.assertEqual(["run_tests", "unittest", "node", "pnpm", "pnpm"], [call["tool"] for call in self.calls()])
        self.assertEqual([["--"], [], [f"{TOOLS}/node_tests.cjs"], ["-C", "viewer", "run", "test"],
                          ["-C", "skills/engineering/statechart/scripts", "run", "test"]], [call["argv"] for call in self.calls()])

    def test_static_and_coverage_rows_run_the_adapter_and_require_its_summary(self):
        """Job: contract: coverage-tools-running.md Declared rows, each static and coverage row runs gate_adapter.py for its stack and gate and requires results/adapters/<stack>-<gate>.json"""
        for stack in STACKS:
            self.fixture.environment[f"REPORT_{stack.upper()}"] = report(stack, 0)
        for gate, operation in (("static", ("gate", "static")), ("coverage", ("report", "coverage"))):
            with self.subTest(gate=gate):
                outcome = self.run_facade(*operation)

                self.assertEqual(0, outcome.code, outcome)
                for stack in STACKS:
                    row = self.rows(outcome)[(stack, gate)]
                    self.assertEqual([PY, f"{TOOLS}/gate_adapter.py", "--stack", stack, "--gate", gate], row["argv"])
                    self.assertEqual([{"path": f"{TOOLS}/results/adapters/{stack}-{gate}.json", "required": True}], row["artifacts"])

    def test_force_run_derives_each_test_verdict_from_the_declared_selectors(self):
        """Job: contract: coverage-tools-running.md Declared rows, under --force-run each stack's test row is derived from its coverage report at the table's suite-verdict selectors"""
        for failed, state in ((False, "passed"), (True, "failed")):
            with self.subTest(failed=failed):
                for stack in STACKS:
                    self.fixture.environment[f"REPORT_{stack.upper()}"] = report(stack, 1 if failed else 0, failed)

                outcome = self.run_facade("--force-run")

                rows = self.rows(outcome)
                self.assertEqual(15, len(rows))
                for stack in STACKS:
                    self.assertEqual((state, []), (rows[(stack, "test")]["state"], rows[(stack, "test")]["argv"]), stack)
                self.assertEqual([], [call for call in self.calls() if call["tool"] != "gate_adapter"])

    def test_mutation_is_the_one_unavailable_capability(self):
        """Job: contract: coverage-tools-running.md Declared rows, every mutation row is unavailable with a reason, Pending DYD-103 on dotnet, python and node and no adopted TypeScript mechanism on viewer and statechart; nothing runs"""
        outcome = self.run_facade("gate", "mutation", "--since", "HEAD")

        self.assertEqual(2, outcome.code, outcome)
        for stack in STACKS:
            row = self.rows(outcome)[(stack, "mutation")]
            self.assertEqual("unavailable", row["state"], stack)
            self.assertTrue(row["reason"])
            if stack in ("dotnet", "python", "node"):
                self.assertEqual("Pending DYD-103", row["reason"])
            else:
                # The spec gives viewer and statechart a different reason: no TypeScript mechanism is adopted (DYD-3431).
                self.assertNotEqual("Pending DYD-103", row["reason"])
                self.assertIn("TypeScript", row["reason"])
        self.assertEqual([], self.calls())
        capabilities = self.run_facade("capabilities")
        self.assertEqual(0, capabilities.code, capabilities)


@unittest.skipUnless(sys.platform == "linux", "Windows is not tested (Balazs, 16 Dec)")
class OutsideGitRootTests(unittest.TestCase):
    def test_outside_git_the_manifest_resolves_from_the_runners_folder(self):
        """Job: contract: testing-facade.md Manifest and adaptation, outside Git the manifest's paths resolve from the runner's folder; an empty .git folder names no repository"""
        fixture = FacadeRepository(self)
        ancestors = [path for path in fixture.scratch.parents if (path / ".git/HEAD").is_file() or (path / ".git").is_file()]
        if ancestors:
            self.skipTest(f"a Git repository at {ancestors[0]} above the temp folder decides the root")
        folder = fixture.scratch / "loose/tools"
        folder.mkdir(parents=True)
        (fixture.scratch / "loose/.git").mkdir()
        shutil.copy2(COVERAGE / "gap_check.py", folder / "gap_check.py")
        (folder / "child.py").write_text((fixture.repo / "tools/child.py").read_text())
        stack = FacadeRepository.stack("one")
        stack["capabilities"]["test"]["command"]["argv"] = ["child.py", "one-test"]
        (folder / "gap_check.json").write_text(json.dumps({"schema": 1, "artifactRoot": "results", "stacks": [stack]}))

        outcome = fixture.run("all", folder=folder)

        self.assertEqual(0, outcome.code, outcome)
        self.assertEqual(folder.resolve(), Path(fixture.launches()[0]["cwd"]).resolve())
        self.assertEqual(1, len(list((folder / "results").glob("run-*/result.json"))))
        self.assertFalse((fixture.scratch / "loose/results").exists())
        self.assertEqual({"commit": "unknown", "dirty": False}, outcome.result["candidate"])


if __name__ == "__main__":
    unittest.main()
