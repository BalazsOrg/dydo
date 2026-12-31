"""The adapter summary gate_adapter.py publishes for each row, at its publication boundary.

Spec: dydo/reference/coverage-tools-results.md, The adapter summary (its field table, tools and
collectors). The cases call `publish` and `gate_tools`, the two functions `main` ends with: a whole
`main` run would start this repository's real collectors, which is the gates area's (DYD-3380). Each
case publishes into its own scratch artifact root and reads only the files written there.
Every expected value is the spec's."""
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest

from facade_fixture import COVERAGE, fixture_parent

sys.path.insert(0, str(COVERAGE))
import gate_adapter  # noqa: E402

CANDIDATE = {"commit": "0123abc", "dirty": True, "sourceFingerprint": "f00d"}


def report(status, findings=(), errors=(), notes=None, collectors=None):
    value = {"status": status, "facts": {"tools": {"pins": {}}, "commands": [{"name": "c"}],
                                         "collectors": collectors or {"one": {"status": status}}},
             "findings": list(findings), "errors": list(errors)}
    if notes is not None:
        value["notes"] = list(notes)
    return value


class AdapterSummaryTests(unittest.TestCase):
    def setUp(self):
        scope = tempfile.TemporaryDirectory(prefix="dydo-summary-test-", dir=fixture_parent())
        self.addCleanup(scope.cleanup)
        self.output = Path(scope.name) / "results"
        self.run = self.output / "assurance" / ("run-" + "a" * 32)
        self.run.mkdir(parents=True)
        self.inventory = self.run / "inventory.json"
        # Bytes, not text: Windows text mode would write \r\n and change the hash.
        self.inventory.write_bytes(b'{"schema": 1}\n')

    def publish(self, gate, value, stack="python"):
        summary = self.output / "adapters" / f"{stack}-{gate}.json"
        code = gate_adapter.publish(summary, self.run, stack, gate, value, CANDIDATE, self.inventory)
        return code, summary

    def test_the_summary_is_published_beside_identical_run_evidence(self):
        """Job: contract: coverage-tools-results.md The adapter summary, one stable summary per row at adapters/<stack>-<gate>.json, with identical bytes at the run's report.json"""
        code, summary = self.publish("static", report("pass"), stack="node")

        self.assertEqual(0, code)
        self.assertEqual(self.output / "adapters/node-static.json", summary)
        self.assertEqual(summary.read_bytes(), (self.run / "report.json").read_bytes())
        payload = json.loads(summary.read_text(encoding="utf-8"))
        self.assertEqual((1, CANDIDATE, "node", "static"), (payload["schema"], payload["candidate"], payload["stack"], payload["gate"]))
        self.assertEqual({"path": f"assurance/run-{'a' * 32}/inventory.json",
                          "sha256": hashlib.sha256(b'{"schema": 1}\n').hexdigest()}, payload["inventory"])
        self.assertEqual(({"pins": {}}, [{"name": "c"}], {"one": {"status": "pass"}}),
                         (payload["tools"], payload["commands"], payload["collectors"]))
        self.assertEqual([path.name for path in sorted((self.output / "adapters").iterdir())], ["node-static.json"])

    def test_the_exit_code_is_0_for_a_clean_pass_1_for_findings_and_2_for_gaps(self):
        """Job: contract: coverage-tools-results.md The adapter summary, exitCode 0 for a clean pass, 1 for findings, 2 for gaps; findings and gaps carry their collector"""
        finding, gap = {"collector": "one", "gate": "complexity"}, {"collector": "one", "message": "no measurement"}
        for value, code in ((report("pass"), 0), (report("fail", findings=[finding]), 1),
                            (report("error", errors=[gap]), 2), (report("error", findings=[finding], errors=[gap]), 2)):
            with self.subTest(status=value["status"], findings=len(value["findings"])):
                exit_code, summary = self.publish("static", value)

                payload = json.loads(summary.read_text(encoding="utf-8"))
                self.assertEqual((code, code), (exit_code, payload["exitCode"]))
                self.assertEqual((value["findings"], value["errors"]), (payload["findings"], payload["gaps"]))
                self.assertEqual(not value["errors"], payload["measurementComplete"])
                self.assertNotIn("notes", payload)

    def test_a_coverage_row_fails_only_on_its_failed_tests_and_notes_never_change_the_exit(self):
        """Job: contract: coverage-tools-results.md The adapter summary, on a coverage row only failed tests are findings, a failed test is exit 1 even beside gaps, and notes leave the exit alone but make the measurement incomplete"""
        failed = {"collector": "python-coverage", "gate": "functional"}
        note = {"collector": "python-coverage", "kind": "no-points", "path": "a.py"}
        gap = {"collector": "python-coverage", "message": "partial"}
        cases = [(report("pass", notes=[note]), 0, False), (report("pass", notes=[]), 0, True),
                 (report("fail", findings=[failed]), 1, True), (report("error", findings=[failed], errors=[gap]), 1, False),
                 (report("error", errors=[gap], notes=[note]), 2, False)]
        for value, code, complete in cases:
            with self.subTest(value=value["status"], notes=value.get("notes")):
                exit_code, summary = self.publish("coverage", value)

                payload = json.loads(summary.read_text(encoding="utf-8"))
                self.assertEqual((code, code, complete), (exit_code, payload["exitCode"], payload["measurementComplete"]))
                self.assertEqual(value.get("notes", []), payload["notes"])

    def test_a_collector_status_must_agree_with_its_findings_and_errors(self):
        """Job: contract: coverage-tools-results.md collectors, a pass hides no finding or error, a fail needs findings and no errors, an error needs an error identity"""
        finding, error = {"gate": "x"}, {"message": "m"}
        for name, value in {"a pass with a finding": report("pass", findings=[finding]),
                            "a pass with an error": report("pass", errors=[error]),
                            "a fail without findings": report("fail"),
                            "a fail with an error": report("fail", findings=[finding], errors=[error]),
                            "an error without an error": report("error"),
                            "an unknown status": report("skipped")}.items():
            with self.subTest(name):
                with self.assertRaises(ValueError):
                    self.publish("static", value)

                self.assertFalse((self.output / "adapters/python-static.json").exists())

    def test_a_surviving_publication_lock_is_an_error_never_a_silent_overwrite(self):
        """Job: contract: coverage-tools-results.md The adapter summary, a surviving <summary>.lock is a publication error, never a silent overwrite"""
        self.publish("static", report("pass"))
        summary = self.output / "adapters/python-static.json"
        before = summary.read_bytes()
        Path(str(summary) + ".lock").write_text("another publisher")

        with self.assertRaises(ValueError):
            self.publish("static", report("fail", findings=[{"gate": "x"}]))

        self.assertEqual(before, summary.read_bytes())
        self.assertEqual("another publisher", Path(str(summary) + ".lock").read_text())
        self.assertEqual({"python-static.json", "python-static.json.lock"}, {path.name for path in summary.parent.iterdir()})


class GateToolsTests(unittest.TestCase):
    """`gate_tools` over a scratch root whose lock files the case writes."""

    LOCKS = {"python": "DynaDocs.Tests/coverage/requirements.lock",
             "javascript": "DynaDocs.Tests/coverage/pnpm-lock.yaml",
             "dotnet": "DynaDocs.Tests/coverage/metrics/packages.lock.json",
             "altcover": ".config/dotnet-tools.json",
             "viewer": "viewer/pnpm-lock.yaml",
             "statechart": "skills/engineering/statechart/scripts/pnpm-lock.yaml"}

    def setUp(self):
        scope = tempfile.TemporaryDirectory(prefix="dydo-tools-test-", dir=fixture_parent())
        self.addCleanup(scope.cleanup)
        self.root = Path(scope.name)

    def write(self, name, text):
        path = self.root / self.LOCKS[name]
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(text.encode())
        return hashlib.sha256(text.encode()).hexdigest()

    def test_each_pin_names_its_lock_its_hash_and_every_resolved_version(self):
        """Job: contract: coverage-tools-results.md tools, each pin names its lock file, that file's SHA-256 and the resolved name-to-version map it contains"""
        pnpm = ("lockfileVersion: '9.0'\nimporters:\n  .:\n    devDependencies:\n      c8:\n        specifier: 12.0.0\n"
                "        version: 12.0.0\n      jscpd:\n        specifier: 5.1.2\n        version: 5.1.2(peer@1.0.0)\n")
        hashes = {"python": self.write("python", "coverage==7.16.0\nruff==0.16.6\n"),
                  "javascript": self.write("javascript", pnpm),
                  "dotnet": self.write("dotnet", json.dumps({"dependencies": {"net10.0": {"Microsoft.CodeAnalysis.CSharp": {"resolved": "5.0.0"}}}})),
                  "altcover": self.write("altcover", json.dumps({"tools": {"altcover.global": {"version": "9.0.102"}}})),
                  "viewer": self.write("viewer", pnpm), "statechart": self.write("statechart", pnpm)}

        pins = gate_adapter.gate_tools(self.root)["pins"]

        resolved = {"python": {"coverage": "7.16.0", "ruff": "0.16.6"}, "javascript": {"c8": "12.0.0", "jscpd": "5.1.2"},
                    "dotnet": {"Microsoft.CodeAnalysis.CSharp": "5.0.0"}, "altcover": {"altcover.global": "9.0.102"},
                    "viewer": {"c8": "12.0.0", "jscpd": "5.1.2"}, "statechart": {"c8": "12.0.0", "jscpd": "5.1.2"}}
        self.assertEqual({name: {"path": self.LOCKS[name], "sha256": hashes[name], "resolved": resolved[name]} for name in self.LOCKS}, pins)

    def test_an_unreadable_or_malformed_lock_keeps_its_path_and_records_why(self):
        """Job: contract: coverage-tools-results.md tools, an unreadable or malformed lock keeps its path and records resolved null with a reason"""
        self.write("dotnet", "{not json")
        self.write("altcover", json.dumps({"no": "tools"}))

        pins = gate_adapter.gate_tools(self.root)["pins"]

        for name in self.LOCKS:
            with self.subTest(name):
                self.assertEqual(self.LOCKS[name], pins[name]["path"])
                self.assertIsNone(pins[name]["resolved"])
                self.assertTrue(pins[name]["reason"])

    def test_both_interpreter_identities_are_recorded(self):
        """Job: contract: coverage-tools-results.md tools, caller is the interpreter that ran the adapter, dependencyBearing the pinned local interpreter, each with its path and SHA-256"""
        interpreters = gate_adapter.gate_tools(self.root)["interpreters"]

        caller = interpreters["caller"]
        self.assertEqual(sys.executable, caller["path"])
        self.assertEqual(hashlib.sha256(Path(sys.executable).read_bytes()).hexdigest(), caller["sha256"])
        self.assertEqual("{}.{}.{}".format(*sys.version_info[:3]), caller["version"])
        bearing = interpreters["dependencyBearing"]
        self.assertTrue(bearing["path"].startswith(".static-gates/python/"))
        self.assertIsNone(bearing["sha256"])
        self.assertTrue(bearing["reason"])


if __name__ == "__main__":
    unittest.main()
