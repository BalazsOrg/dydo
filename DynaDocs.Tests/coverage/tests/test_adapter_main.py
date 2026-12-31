"""gate_adapter.py run as a process, end to end, with its collectors stood in at their module seam.

The adapter imports each collector by name from its own folder (`gate_collect`, `gate_discovery`, and
`python_coverage`, `python_join`, `python_platform` for Python coverage). Each case copies the adapter
and the real modules its publication path uses into a scratch tools folder, beside stand-in collector
modules. It then runs `gate_adapter.py --root <scratch repo> --output <scratch output>` in an
environment built from nothing. So `main`'s candidate, inventory artifact, tools, environment
set-up, command log, publication and lock run unchanged. The stand-in `Collectors` runs real
commands through the real `gate_run.CommandLog`.

Spec: dydo/reference/coverage-tools-results.md, The adapter summary (tools, commands, collectors) and
the paragraph on APPDATA and NUGET_PACKAGES. Every expected value is the spec's."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import unittest

from facade_fixture import COVERAGE, FacadeRepository, git

REAL = ("gate_adapter.py", "gate_run.py", "gate_policy.py", "gate_versions.py", "python_suite.py", "run_tests.py", "inventory.py",
        "gate_inventory.py", "sync_testing_example.py")

COLLECTORS = '''import json, os, sys
from pathlib import Path
from gate_run import CommandLog, result
from inventory import build_file_rows, git_file_state, source_fingerprint

MODE = os.environ.get("STANDIN_MODE", "pass")


class Collectors:
    def __init__(self, root, output):
        self.root, self.output = Path(root), Path(output)
        self.output.mkdir(parents=True, exist_ok=True)
        self.log = CommandLog(root, self.output / "commands")
        self.paths, self.inventory, self.discovery, self.stack = [], None, None, None

    def projects(self):
        return result({"projects": []})

    def source_inventory(self):
        paths, deleted = git_file_state(self.root)
        files = build_file_rows(self.root, paths, deleted)
        self.inventory = {"schema": 1, "files": [], "sources": [], "excluded": [], "projects": [], "errors": [],
                          "candidate": {"sourceFingerprint": source_fingerprint(files)}}
        return result({"files": len(files)})

    def repository_inputs(self, fingerprint):
        return result({"fingerprint": fingerprint})

    def python_source(self):
        probe = "import os; print(os.environ.get('APPDATA')); print(os.environ.get('NUGET_PACKAGES'))"
        self.log.run("python-source", [sys.executable, "-c", probe], environment={"SUPPLIED_BY_GATE": "yes"})
        (self.output / "python-source.json").write_text('{"raw": true}')
        if MODE == "finding":
            return result({}, findings=[{"gate": "complexity", "path": "a.py"}])
        if MODE == "error":
            return result({}, errors=[{"message": "the stand-in could not measure"}])
        return result({"checked": 1})

    def python_dead_code(self):
        self.log.run("python-dead-code", [sys.executable, "-c", "print('second')"])
        return result({})

    def python_dependencies(self):
        return result({})
'''

STANDINS = {
    "gate_collect.py": COLLECTORS,
    "gate_discovery.py": "def ordinary_discovery(root, paths):\n    return {}\n",
    "python_coverage.py": ("import os\nfrom pathlib import Path\n\ndef collect(root, raw, sources, argv):\n"
                           "    Path(raw).mkdir(parents=True)\n    (Path(raw) / 'coverage.json').write_text('{}')\n"
                           "    return int(os.environ.get('STANDIN_SUITE_EXIT', '0'))\n"),
    "python_join.py": "def collect(root, raw, sources):\n    return []\n",
    "python_platform.py": ("def load_selection(root, sources, platform):\n    return {}\n\n"
                           "def scope(root, joined, platform, selection):\n    return joined, selection\n"),
}


@unittest.skipUnless(sys.platform == "linux", "Windows is not tested (Balazs, 16 Dec)")
class AdapterMainTests(unittest.TestCase):
    def setUp(self):
        self.fixture = FacadeRepository(self)
        self.tools = self.fixture.scratch / "adapter"
        self.tools.mkdir()
        for name in REAL:
            shutil.copy2(COVERAGE / name, self.tools / name)
        for name, text in STANDINS.items():
            (self.tools / name).write_text(text, encoding="utf-8")
        self.root = self.fixture.repo
        self.interpreter = self.root / ".static-gates/python/bin/python"
        self.interpreter.parent.mkdir(parents=True)
        self.interpreter.write_text("the installed interpreter")
        (self.root / "a.py").write_text("x = 1\n")
        git(self.root, "add", ".", environment=self.fixture.environment)
        git(self.root, "commit", "--quiet", "-m", "fixture", environment=self.fixture.environment)
        self.output = self.fixture.scratch / "output"
        self.env = {**self.fixture.environment, "SENTINEL_SECRET": "do-not-publish-me"}

    def adapter(self, gate="static", **variables):
        command = [sys.executable, str(self.tools / "gate_adapter.py"), "--stack", "python", "--gate", gate,
                   "--root", str(self.root), "--output", str(self.output)]
        return subprocess.run(command, cwd=self.root, env={**self.env, **variables}, capture_output=True, text=True, timeout=120)

    def summary(self, gate="static"):
        path = self.output / f"adapters/python-{gate}.json"
        return path, json.loads(path.read_text(encoding="utf-8"))

    def runs(self):
        return sorted((self.output / "assurance").glob("run-*"))

    def test_main_publishes_the_summary_beside_identical_run_evidence(self):
        """Job: contract: coverage-tools-results.md The adapter summary, main publishes adapters/<stack>-<gate>.json with identical bytes at assurance/run-<32 hex>/report.json, beside that run's inventory.json"""
        result = self.adapter()

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        path, payload = self.summary()
        (run,) = self.runs()
        self.assertRegex(run.name, r"^run-[0-9a-f]{32}$")
        self.assertEqual(path.read_bytes(), (run / "report.json").read_bytes())
        inventory = run / "inventory.json"
        self.assertEqual({"path": f"assurance/{run.name}/inventory.json",
                          "sha256": hashlib.sha256(inventory.read_bytes()).hexdigest()}, payload["inventory"])
        head = subprocess.run(["git", "-C", str(self.root), "rev-parse", "HEAD"], capture_output=True, text=True,
                              env=self.fixture.environment).stdout.strip()
        self.assertEqual((1, "python", "static", head, 0, True),
                         (payload["schema"], payload["stack"], payload["gate"], payload["candidate"]["commit"],
                          payload["exitCode"], payload["measurementComplete"]))

    def test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment(self):
        """Job: contract: coverage-tools-results.md commands, ordered native rows with run-relative stream paths and their hashes, and only what the gate supplied as environment"""
        self.adapter()

        _, payload = self.summary()
        (run,) = self.runs()
        names = [command["name"] for command in payload["commands"]]
        self.assertEqual(["python-source", "python-dead-code"], names[-2:])
        source = payload["commands"][-2]
        self.assertEqual({"SUPPLIED_BY_GATE": "yes"}, source["environment"])
        self.assertEqual([sys.executable, "-c"], source["argv"][:2])
        for stream in ("stdout", "stderr"):
            self.assertFalse(Path(source[stream]).is_absolute(), source[stream])
            self.assertEqual(hashlib.sha256((run / source[stream]).read_bytes()).hexdigest(), source[stream + "Sha256"])
        self.assertEqual(0, source["exit"])
        self.assertNotIn("do-not-publish-me", self.summary()[0].read_text(encoding="utf-8"))

    def test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting(self):
        """Job: contract: coverage-tools-results.md collectors, before collecting the adapter sets APPDATA to dydo/_system/.local/appdata and defaults NUGET_PACKAGES to ~/.nuget/packages"""
        for nuget, expected in ((None, f"{self.env['HOME']}/.nuget/packages"), ("/caller/packages", "/caller/packages")):
            with self.subTest(nuget=nuget):
                shutil.rmtree(self.output, ignore_errors=True)
                variables = {"NUGET_PACKAGES": nuget} if nuget else {}

                self.adapter(**variables)

                _, payload = self.summary()
                (run,) = self.runs()
                seen = (run / payload["commands"][-2]["stdout"]).read_text().splitlines()
                self.assertEqual([str(self.root / "dydo/_system/.local/appdata"), expected], seen)

    def test_collector_rows_carry_their_status_artifacts_and_the_exit(self):
        """Job: contract: coverage-tools-results.md collectors, each collector row carries status and run-relative artifacts with hashes; findings exit 1 and errors exit 2, each tagged with its collector"""
        for mode, code, status in (("pass", 0, "pass"), ("finding", 1, "fail"), ("error", 2, "error")):
            with self.subTest(mode=mode):
                shutil.rmtree(self.output, ignore_errors=True)

                result = self.adapter(STANDIN_MODE=mode)

                self.assertEqual(code, result.returncode, result.stdout + result.stderr)
                _, payload = self.summary()
                (run,) = self.runs()
                row = payload["collectors"]["python-source"]
                self.assertEqual(status, row["status"])
                (artifact,) = row["artifacts"]
                self.assertEqual(hashlib.sha256((run / artifact["path"]).read_bytes()).hexdigest(), artifact["sha256"])
                self.assertTrue(artifact["path"].endswith("python-source.json"))
                tagged = payload["findings"] + payload["gaps"]
                self.assertEqual([] if mode == "pass" else ["python-source"], [item["collector"] for item in tagged])

    def test_tools_record_the_installed_dependency_bearing_interpreter(self):
        """Job: contract: coverage-tools-results.md tools, dependencyBearing is the pinned local interpreter with its SHA-256, caller the interpreter that ran the adapter"""
        self.adapter()

        interpreters = self.summary()[1]["tools"]["interpreters"]
        self.assertEqual({"path": ".static-gates/python/bin/python",
                          "sha256": hashlib.sha256(b"the installed interpreter").hexdigest()}, interpreters["dependencyBearing"])
        self.assertEqual(sys.executable, interpreters["caller"]["path"])

    def test_a_surviving_lock_exits_2_and_keeps_the_run_report(self):
        """Job: contract: coverage-tools-results.md The adapter summary, a surviving <summary>.lock is a publication error worth exit 2, never a silent overwrite, and the run keeps its report"""
        lock = self.output / "adapters/python-static.json.lock"
        lock.parent.mkdir(parents=True)
        lock.write_text("another publisher")

        result = self.adapter()

        self.assertEqual(2, result.returncode, result.stdout + result.stderr)
        self.assertFalse((self.output / "adapters/python-static.json").exists())
        self.assertEqual("another publisher", lock.read_text())
        (run,) = self.runs()
        report = json.loads((run / "report.json").read_text(encoding="utf-8"))
        self.assertEqual(2, report["exitCode"])
        self.assertTrue(any("lock" in gap.get("message", "") for gap in report["gaps"]), report["gaps"])

    def test_a_coverage_wrapper_row_inherits_its_streams(self):
        """Job: contract: coverage-tools-results.md commands, the python-coverage wrapper row records null streams with streams inherited and only the supplied environment; a failed suite exits 1"""
        for suite, code in (("0", 0), ("1", 1)):
            with self.subTest(suite_exit=suite):
                shutil.rmtree(self.output, ignore_errors=True)

                result = self.adapter("coverage", STANDIN_SUITE_EXIT=suite, DYDO_ROW_DEADLINE="12345.5")

                self.assertEqual(code, result.returncode, json.dumps(self.summary("coverage")[1]["gaps"]))
                _, payload = self.summary("coverage")
                (row,) = [command for command in payload["commands"] if command["name"] == "python-coverage"]
                self.assertEqual((None, None, None, None, "inherited"),
                                 (row["stdout"], row["stderr"], row["stdoutSha256"], row["stderrSha256"], row["streams"]))
                self.assertEqual({"APPDATA": str(self.root / "dydo/_system/.local/appdata"),
                                  "NUGET_PACKAGES": f"{self.env['HOME']}/.nuget/packages", "DYDO_ROW_DEADLINE": "12345.5"},
                                 row["environment"])
                self.assertEqual(int(suite), row["exit"])


if __name__ == "__main__":
    unittest.main()
