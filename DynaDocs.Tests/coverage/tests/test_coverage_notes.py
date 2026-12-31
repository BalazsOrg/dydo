"""Coverage is a metric, not a gate (DR 068 G1, DYD-2355): the coverage row's notes.

A coverage row exits 1 only when its own tests fail. Unreached code, unmeasurable files and a target or
callable a tool left out of its output land in the report as notes, exit 0. Split from
test_coverage_metric.py by responsibility; the shared fixtures are in coverage_metric_fixtures.py."""
import json
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from coverage_case import case_directory
from coverage_metric_fixtures import _JS_JOIN_DRIVER, ROOT, TOOLS, _Run, _module, _node_report, bounded_environment


class CoverageRowExitTests(unittest.TestCase):
    def test_an_unmeasurable_file_is_a_note_and_exits_0(self):
        """Job: contract: DR 068 G1, DYD-2355, a file the tool cannot measure (extensionless
        JavaScript) and an unreached line land in the report and exit 0"""
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            report = _node_report(run, ['lib/a.js', 'bin/tool'], [_module('lib/a.js')])
            exit_code, payload = run.publish('node', report)
        self.assertEqual(0, exit_code)
        self.assertEqual([], payload['gaps'])
        self.assertEqual(['bin/tool'], [note['path'] for note in payload['notes']])
        self.assertFalse(payload['measurementComplete'])
        from report import render
        self.assertIn('note: javascript-coverage: bin/tool: Extensionless JavaScript', render(payload))

    def test_a_cognitive_finding_no_longer_fails_the_coverage_row(self):
        """Job: contract: DR 068 G1, DYD-2355, the coverage row leaves the cognitive and parameter
        limits to `gate static`, so a callable over them exits 0"""
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            report = _node_report(run, ['lib/a.js'], [_module('lib/a.js', cognitive=25)])
            exit_code, payload = run.publish('node', report)
        self.assertEqual(0, exit_code)
        self.assertEqual([], payload['findings'])
        self.assertTrue(payload['measurementComplete'])

    def test_an_executable_module_without_points_is_a_note_and_exits_0(self):
        """Job: contract: DR 068 G1, DYD-2355, an executable module the tool measured no point in is a
        note, never a failure"""
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            report = _node_report(run, ['lib/a.js', 'lib/b.js'],
                                  [_module('lib/a.js'), _module('lib/b.js', lines={}, methods=[])])
            exit_code, payload = run.publish('node', report)
        self.assertEqual(0, exit_code)
        self.assertEqual([('lib/b.js', 'no-points')], [(note['path'], note['kind']) for note in payload['notes']])

    def test_failed_tests_still_exit_1(self):
        """Job: contract: DR 068 G1, DYD-2355, the run's own failed tests are the one measured failure"""
        import gate_adapter
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([{'path': 'lib/a.js', 'language': 'javascript', 'role': 'target'}])
            run.raw.mkdir()
            with (mock.patch.object(gate_adapter, 'run_coverage_command', return_value=1),
                  mock.patch('inventory.git_file_state', return_value=([], [])),
                  mock.patch('gate_collect.repository_inputs', return_value={'facts': {}, 'errors': []})):
                report = gate_adapter.collect_node_coverage(ROOT, run.raw, run.inventory, 'f')
            exit_code, payload = run.publish('node', report)
        self.assertEqual(1, exit_code)
        self.assertEqual(['functional'], [finding['gate'] for finding in payload['findings']])

class JoinAbsenceTests(unittest.TestCase):
    """A target or callable the tool left out of its output is a note; integrity faults still raise."""

    def test_a_typescript_module_or_callable_absent_from_lcov_is_a_note_and_exits_0(self):
        """Job: contract: DR 068 G1, DYD-2355, an executable viewer module with no LCOV record and a
        callable with no LCOV point land in the report as notes, and the row exits 0.
        Trap: DYD-4944 the renderer showed 100% for a missing measurement."""
        import gate_adapter
        from report import render
        walked = {'viewer/src/a.ts': {'runtime': True, 'methods': [], 'module': {'cc': 1, 'cognitive': 0}},
                  'viewer/src/types.ts': {'runtime': False, 'methods': [], 'module': {'cc': 1, 'cognitive': 0}},
                  'viewer/src/b.ts': {'runtime': True, 'module': {'cc': 1, 'cognitive': 0}, 'methods': [
                      {'id': 'b::f', 'line': 10, 'end_line': 12, 'start': 0, 'end': 5, 'cc': 1,
                       'cognitive': 1, 'parameters': 0, 'constructor': False}]}}
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([{'path': path, 'language': 'typescript', 'role': 'target'} for path in walked])
            run.raw.mkdir()
            lcov = run.raw / 'lcov.info'
            lcov.write_text('SF:viewer/src/b.ts\nDA:1,1\nend_of_record\n', encoding='utf-8')
            campaign = {'runner': 'vitest', 'stack': 'viewer', 'base': ROOT, 'lcov': lcov, 'failing': [],
                        'facts': {'child_exit': 0, 'suite_exit': 0}, 'commands': [], 'artifacts': []}
            with mock.patch.object(gate_adapter, '_walked_targets', return_value=(walked, [], [])):
                report = gate_adapter._typescript_coverage(ROOT, run.raw, run.inventory, campaign)
            exit_code, payload = run.publish('viewer', report)
        self.assertEqual(0, exit_code)
        self.assertEqual([('viewer/src/a.ts', 'absent-from-campaign', None), ('viewer/src/b.ts', 'no-points', 'b::f')],
                         [(note['path'], note['kind'], note['member']) for note in payload['notes']])
        self.assertFalse(payload['measurementComplete'])
        text = render(payload)
        self.assertIn('viewer/src/a.ts: Istanbul LCOV has no record for this executable module', text)
        self.assertNotRegex(text, r'viewer/src/a\.ts:.*%')
        self.assertIn('viewer/src/b.ts: lines 1/1 (100.0%), branches 0/0 (100.0%)', text)
        self.assertIn('viewer/src/types.ts: lines 0/0 (100.0%), branches 0/0 (100.0%)', text)

    def test_a_python_module_absent_from_coverage_py_is_a_note_while_a_foreign_file_still_raises(self):
        """Job: contract: DR 068 G1, DYD-2355, a target coverage.py left out of its report is a note;
        a report naming a file outside the targets is still a malformed report"""
        import hashlib
        from gate_policy import coverage_notes
        from python_join import collect
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            source = 'def f():\n    return 1\n'
            (root / 'a.py').write_text(source, encoding='utf-8')
            digest = hashlib.sha256(source.encode('utf-8')).hexdigest()
            (root / 'counters.json').write_text(json.dumps(
                {'sources': {str(root / 'a.py'): digest}, 'callables': [], 'modules': []}), encoding='utf-8')

            def report(files):
                (root / 'coverage.json').write_text(json.dumps(
                    {'meta': {'version': '7.16.0', 'branch_coverage': True}, 'files': files}), encoding='utf-8')
                return collect(root, root, ['a.py'])

            modules = report({})
            self.assertEqual([('a.py', 'absent-from-campaign')],
                             [(note['path'], note['kind']) for note in coverage_notes(modules)])
            with self.assertRaisesRegex(ValueError, 'outside the target inventory'):
                report({'other.py': {}})

    def test_a_javascript_module_or_callable_absent_from_c8_or_v8_is_a_note(self):
        """Job: contract: DR 068 G1, DYD-2355, a target c8 left out and a callable V8 left out are notes,
        not a failed JavaScript join"""
        from gate_policy import coverage_notes
        with case_directory() as folder:
            root, output = Path(folder).resolve() / 'repo', Path(folder).resolve() / 'out'
            (root / 'lib').mkdir(parents=True)
            (output / 'tmp').mkdir(parents=True)
            for name in ('a.js', 'b.js'):
                (root / 'lib' / name).write_text('function f() {}\n', encoding='utf-8')
            measured = str(root / 'lib' / 'a.js')
            (output / 'coverage-final.json').write_text(json.dumps({measured: {
                'path': measured, 's': {'0': 1}, 'branchMap': {}, 'b': {}, 'fnMap': {}, 'f': {},
                'statementMap': {'0': {'start': {'line': 1, 'column': 0}, 'end': {'line': 1, 'column': 15}}}}}),
                encoding='utf-8')
            driver = Path(folder) / 'driver.cjs'
            driver.write_text(_JS_JOIN_DRIVER, encoding='utf-8')
            joined = subprocess.run(['node', str(driver), str(TOOLS / 'javascript_coverage.cjs'), str(root),
                                     str(output), json.dumps(['lib/a.js', 'lib/b.js'])],
                                    capture_output=True, text=True, env=bounded_environment(folder))
        self.assertEqual(0, joined.returncode, joined.stderr)
        notes = coverage_notes(json.loads(joined.stdout)['modules'])
        self.assertEqual([('lib/a.js', 'no-points', 'f'), ('lib/b.js', 'absent-from-campaign', None)],
                         [(note['path'], note['kind'], note['member']) for note in notes])
if __name__ == '__main__':
    unittest.main()
