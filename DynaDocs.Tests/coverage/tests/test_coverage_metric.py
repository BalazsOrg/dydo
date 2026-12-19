"""Coverage is a metric, not a gate (DR 068 G1, DYD-2355).

`report coverage` measures it and `gate coverage` stays its alias through 4.0.0. A coverage row exits 1
only when its own tests fail and 2 only when it produces no report: unreached code, unmeasurable
files, sources absent from the campaign, modules without points and the static row's cognitive and
parameter limits all land in the report with exit 0. A platform union refuses only reports of
different commits; failed tests and a missing, partial or gapped platform report are notes. In the
manual Coverage workflow each leg's plain test step decides its job, never its coverage report."""
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from coverage_metric_fixtures import _JS_JOIN_DRIVER, _Run, bounded_environment

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
ROOT = TOOLS.parents[1]


class PointlessModuleTests(unittest.TestCase):
    """A module with callables but no measured line is executable and unmeasured: a note, never exit 2."""

    def test_a_typescript_record_with_no_line_and_a_callable_is_a_note_and_exits_0(self):
        """Job: contract: DR 068 G1, DYD-2355, an LCOV record with no measured line for a module the
        walker finds code in is a no-points note, and the row exits 0"""
        import gate_adapter
        walked = {'viewer/src/c.ts': {'runtime': True, 'module': {'cc': 1, 'cognitive': 0}, 'methods': [
            {'id': 'c::f', 'line': 1, 'end_line': 2, 'start': 0, 'end': 5, 'cc': 1,
             'cognitive': 1, 'parameters': 0, 'constructor': False}]}}
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([{'path': 'viewer/src/c.ts', 'language': 'typescript', 'role': 'target'}])
            run.raw.mkdir()
            lcov = run.raw / 'lcov.info'
            lcov.write_text('SF:viewer/src/c.ts\nend_of_record\n', encoding='utf-8')
            campaign = {'runner': 'vitest', 'stack': 'viewer', 'base': ROOT, 'lcov': lcov, 'failing': [],
                        'facts': {'child_exit': 0, 'suite_exit': 0}, 'commands': [], 'artifacts': []}
            with mock.patch.object(gate_adapter, '_walked_targets', return_value=(walked, [], [])):
                report = gate_adapter._typescript_coverage(ROOT, run.raw, run.inventory, campaign)
            exit_code, payload = run.publish('viewer', report)
        self.assertEqual(0, exit_code)
        self.assertEqual([('viewer/src/c.ts', 'no-points')], [(note['path'], note['kind']) for note in payload['notes']])

    def test_a_javascript_module_with_no_line_and_a_callable_is_a_note(self):
        """Job: contract: DR 068 G1, DYD-2355, a c8 row with no statement for a module that has a
        callable is a no-points note, not a declarative module carrying executable facts"""
        from gate_policy import coverage_notes
        with tempfile.TemporaryDirectory() as folder:
            root, output = Path(folder).resolve() / 'repo', Path(folder).resolve() / 'out'
            (root / 'lib').mkdir(parents=True)
            (output / 'tmp').mkdir(parents=True)
            (root / 'lib' / 'a.js').write_text('function f() {}\n', encoding='utf-8')
            measured = str(root / 'lib' / 'a.js')
            (output / 'coverage-final.json').write_text(json.dumps({measured: {
                'path': measured, 's': {}, 'statementMap': {}, 'branchMap': {}, 'b': {}, 'fnMap': {}, 'f': {}}}),
                encoding='utf-8')
            driver = Path(folder) / 'driver.cjs'
            driver.write_text(_JS_JOIN_DRIVER, encoding='utf-8')
            joined = subprocess.run(['node', str(driver), str(TOOLS / 'javascript_coverage.cjs'), str(root),
                                     str(output), json.dumps(['lib/a.js'])], capture_output=True, text=True,
                                    env=bounded_environment(folder))
        self.assertEqual(0, joined.returncode, joined.stderr)
        self.assertEqual([('lib/a.js', 'no-points')],
                         [(note['path'], note['kind']) for note in coverage_notes(json.loads(joined.stdout)['modules'])])

    def test_a_python_module_the_platform_scope_drops_is_still_noted(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2363, a Python module with a callable and no measured
        line is noted before the platform scope drops it"""
        import gate_adapter
        selection = {'schema': 1, 'neutral': 'linux', 'native': {}}
        method = {'kind': 'FunctionDef', 'line': 1, 'end_line': 2, 'cc': 1, 'cognitive': 1, 'parameters': 0,
                  'constructor': False}
        joined = [{'path': 'a.py', 'language': 'python', 'executable': True, 'lines': {'1': 1}, 'branches': {},
                   'methods': [{**method, 'id': 'f:1:0', 'body_lines': {'1': 1}, 'covered': 1, 'total': 1}]},
                  {'path': 'b.py', 'language': 'python', 'executable': False, 'lines': {}, 'branches': {},
                   'methods': [{**method, 'id': 'g:1:0', 'body_lines': {}, 'covered': 0, 'total': 0}]}]
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            root = Path(folder).resolve() / 'repo'
            root.mkdir()
            for path in ('a.py', 'b.py'):
                (root / path).write_text('def f():\n    return 1\n', encoding='utf-8')
            run.write_inventory([{'path': path, 'language': 'python', 'role': 'target'} for path in ('a.py', 'b.py')])
            with (mock.patch('python_coverage.collect', return_value=0),
                  mock.patch('python_join.collect', return_value=joined),
                  mock.patch('python_platform.load_selection', return_value=selection),
                  mock.patch.object(sys, 'platform', 'linux')):
                report = gate_adapter.collect_python_coverage(root, run.raw, run.inventory)
            exit_code, payload = run.publish('python', report)
        self.assertEqual(0, exit_code)
        self.assertEqual(['a.py'], [module['path'] for module in payload['collectors']['python-coverage']['facts']['modules']])
        self.assertEqual([('b.py', 'no-points')], [(note['path'], note['kind']) for note in payload['notes']])


_STATECHART_SELECTION = {'schema': 1, 'neutral': 'linux', 'native': {},
                         'windows_tests': {'reason': 'r', 'tests': ['test/a.test.ts'], 'names': ['a', 'b']}}


class RecordedTestVerdictTests(unittest.TestCase):
    """The tests' own record decides failed tests; a measurement that fails around passing tests,
    or leaves no record of them, is no report, exit 2 (DYD-2495)."""

    @staticmethod
    def statechart_campaign(folder, test):
        """javascript_coverage.cjs --typescript-run over `node --test` of one test file `test`;
        returns the campaign's exit and the suite verdict node's TAP reporter recorded."""
        import gate_adapter
        folder = Path(folder).resolve()
        package, output, tap = folder / 'package', folder / 'raw' / 'istanbul', folder / 'suite.tap'
        package.mkdir()
        (package / 'a.test.cjs').write_text(test, encoding='utf-8')
        config = folder / 'config.json'
        config.write_text(json.dumps({'root': str(folder), 'cwd': str(package), 'targets': [],
                                      'output': str(output)}), encoding='utf-8')
        campaign = subprocess.run(['node', str(TOOLS / 'javascript_coverage.cjs'), '--typescript-run', str(config),
                                   '--test', '--test-reporter=tap', f'--test-reporter-destination={tap}',
                                   'a.test.cjs'], capture_output=True, text=True, env=bounded_environment(folder))
        return campaign, gate_adapter._node_test_suite(tap)[0]

    def test_a_statechart_receipt_that_cannot_be_written_after_passing_tests_exits_2(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2495, a test worker whose coverage receipt throws at
        exit after its assertions passed leaves its tests passed and the campaign without a report,
        exit 2; a failing test still fails the suite"""
        lost = ("require('node:test')('a', () => { globalThis.__dydo_ts_coverage__ = { lost: 1n }; });\n")
        with tempfile.TemporaryDirectory() as folder:
            campaign, suite = self.statechart_campaign(folder, lost)
        self.assertEqual(0, suite, campaign.stdout)
        self.assertEqual(2, campaign.returncode, campaign.stderr)
        self.assertIn('receipts were not written after the tests passed', campaign.stderr)
        with tempfile.TemporaryDirectory() as folder:
            campaign, suite = self.statechart_campaign(folder, "require('node:test')('a', () => { throw 1; });\n")
        self.assertEqual(1, suite, campaign.stdout)
        self.assertEqual(1, campaign.returncode, campaign.stderr)

    @unittest.skipIf(sys.platform == 'win32' or getattr(os, 'geteuid', lambda: 1)() == 0,
                     'POSIX folder permissions, which a superuser ignores')
    def test_a_receipt_folder_that_loses_write_access_after_passing_tests_exits_2(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2498, when the receipt folder stops accepting writes
        while the TAP report still can, a passing test stays passed and the campaign has no report, exit 2"""
        locks = ("const fs = require('node:fs');\n"
                 "const { output } = JSON.parse(fs.readFileSync(process.env.DYDO_TYPESCRIPT_COVERAGE, 'utf8'));\n"
                 "require('node:test')('a', () => { fs.chmodSync(output, 0o500); });\n")
        with tempfile.TemporaryDirectory() as folder:
            try:
                campaign, suite = self.statechart_campaign(folder, locks)
            finally:
                os.chmod(Path(folder) / 'raw' / 'istanbul', 0o700)
        self.assertEqual(0, suite, campaign.stdout)
        self.assertEqual(2, campaign.returncode, campaign.stderr)
        self.assertIn('receipts were not written after the tests passed', campaign.stderr)


if __name__ == '__main__':
    unittest.main()
