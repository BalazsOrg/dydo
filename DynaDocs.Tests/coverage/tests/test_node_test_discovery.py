"""Which JavaScript files the source inventory counts as Node tests (gate_discovery.ordinary_discovery)."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from workflow_fixtures import ROOT

sys.path.insert(0, str(ROOT / "DynaDocs.Tests/coverage"))
from gate_discovery import ordinary_discovery

LIST = "console.log(JSON.stringify(require('./DynaDocs.Tests/coverage/node_tests.cjs').maintainedTests('.')))"


def found(root, paths):
    return [row["file"] for row in ordinary_discovery(root, paths) if row["id"].endswith("#node-test")]


class NodeTestDiscoveryTests(unittest.TestCase):
    def test_every_file_the_node_runner_runs_is_counted_as_a_test(self):
        """Job: trap: DYD-4976, two ESLint suites that register through a helper were counted as code to measure."""
        listed = subprocess.run(["node", "-e", LIST], cwd=ROOT, capture_output=True, text=True, encoding="utf-8", check=True)
        run = [Path(path).resolve().relative_to(ROOT).as_posix() for path in json.loads(listed.stdout)]
        self.assertGreater(len(run), 30)
        self.assertEqual(sorted(run), sorted(found(ROOT, run)))

    def test_only_a_file_whose_tests_node_registers_counts(self):
        """Job: edge: DYD-4976, a test file counts by its own node:test or by that of a module beside it, and by nothing else."""
        files = {"direct.test.mjs": "import { test } from 'node:test';\ntest('a', () => {});\n",
                 "helped.test.mjs": "import { verify } from './harness.mjs';\nverify('a', []);\n",
                 "harness.mjs": "import { it } from 'node:test';\nexport const verify = (name) => it(name, () => {});\n",
                 "vitest.test.ts": "import { it } from 'vitest';\nimport { value } from './value.mjs';\nit('a', () => {});\n",
                 "value.mjs": "export const value = 'node:test';\n",
                 "gone.test.mjs": "import { verify } from './missing.mjs';\nverify('a', []);\n"}
        with tempfile.TemporaryDirectory() as folder:
            for name, text in files.items():
                (Path(folder) / name).write_text(text, encoding="utf-8")
            self.assertEqual(["direct.test.mjs", "helped.test.mjs"], found(Path(folder), list(files)))


if __name__ == "__main__":
    unittest.main()
