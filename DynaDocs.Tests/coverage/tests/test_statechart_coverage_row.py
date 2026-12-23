"""The statechart coverage row's platform verdicts, published as the adapter publishes them
(coverage-tools-statics.md Statechart platform measurement, DR 068 and its amendments).

Moved here from `test_coverage_metric.py` under the DYD-3377 map, which gives both rows to part 4. Each
row hands the adapter one campaign's record. The two steps that start node with the coverage package's
modules, the TypeScript walker and the Istanbul denominator, are replaced by their results; that install
is held (DYD-3390), and their own rows belong to DYD-3390."""
import json
import unittest
from unittest import mock

from platform_fixtures import Scratch, write, write_json

SELECTION = {'schema': 1, 'neutral': 'linux', 'native': {},
             'windows_tests': {'reason': 'they reach the job guard', 'tests': ['test/a.test.ts'],
                               'names': ['job owns its child', 'handshake fails early']}}
CANDIDATE = {'commit': 'c0ffee', 'dirty': False, 'sourceFingerprint': 'f'}


class StatechartCoverageRowTests(unittest.TestCase):
    def setUp(self):
        scratch = Scratch(self)
        self.root = scratch.folder('project')
        self.run = scratch.folder('results/assurance/run-1')
        self.raw = self.run / 'raw-1'
        self.raw.mkdir()
        self.summary = scratch.path / 'results/adapters/statechart-coverage.json'
        self.inventory = write_json(self.run / 'inventory.json', {'schema': 1, 'sources': [], 'projects': []})

    def published(self, platform, measured):
        """The row's exit and summary after the adapter judged one passing campaign on `platform`."""
        import gate_adapter
        campaign = {'runner': 'node --test', 'stack': 'statechart', 'base': self.root, 'lcov': self.raw / 'lcov.info',
                    'failing': [], 'platform': platform, 'selection': SELECTION,
                    'facts': {'child_exit': 0, 'suite_exit': 0}, 'commands': [], 'artifacts': []}
        with (mock.patch.object(gate_adapter, '_walked_targets', return_value=({}, [], [])),
              mock.patch('statechart_platform.measured_modules', return_value=measured)):
            report = gate_adapter._typescript_coverage(self.root, self.raw, self.inventory, campaign)
        code = gate_adapter.publish(self.summary, self.run, 'statechart', 'coverage', report, CANDIDATE, self.inventory)
        return code, json.loads(self.summary.read_text(encoding='utf-8'))

    def test_a_selected_windows_case_that_skipped_fails_the_row_by_name(self):
        """Job: contract: coverage-tools-statics.md and DR 068 amendment 2026-11-18, every selected Windows case
        must pass without a skip: a skipped one fails the row, exit 1, naming that case"""
        write(self.raw / 'suite.tap', 'ok 1 - job owns its child\nok 2 - handshake fails early # SKIP\n')
        # A measurement the platform scope accepts, so a row that let the skip pass would complete, exit 0.
        write(self.root / 's/a.ts', 'export function f() {}\n')
        measured = [{'path': 's/a.ts', 'language': 'typescript', 'executable': True, 'lines': {'1': 1},
                     'branches': {}, 'methods': [{'id': 'a::f', 'kind': 'callable', 'line': 1, 'end_line': 1,
                                                  'cc': 1, 'cognitive': 0, 'parameters': 0, 'constructor': False,
                                                  'body_lines': {'1': 1}, 'covered': 1, 'total': 1}]}]
        code, payload = self.published('windows', measured)
        self.assertEqual(1, code)
        self.assertEqual([['handshake fails early']], [finding['failingTests'] for finding in payload['findings']])

    def test_a_module_with_a_callable_and_no_measured_line_is_noted_though_the_scope_drops_it(self):
        """Job: contract: coverage-tools-coverage.md and DR 068 amendment 2026-12-09, a module with callables but
        no measured point is a no-points note, exit 0, though the platform scope keeps only measured lines"""
        callable_row = {'kind': 'callable', 'line': 1, 'end_line': 2, 'cc': 1, 'cognitive': 1, 'parameters': 0,
                        'constructor': False}
        measured = [{'path': 's/a.ts', 'language': 'typescript', 'executable': True, 'lines': {'1': 1}, 'branches': {},
                     'methods': [{**callable_row, 'id': 'a::f', 'body_lines': {'1': 1}, 'covered': 1, 'total': 1}]},
                    {'path': 's/b.ts', 'language': 'typescript', 'executable': False, 'lines': {}, 'branches': {},
                     'methods': [{**callable_row, 'id': 'b::g', 'body_lines': {}, 'covered': 0, 'total': 0}]}]
        for module in measured:
            write(self.root / module['path'], 'export function f() {}\n')
        code, payload = self.published('linux', measured)
        self.assertEqual(0, code)
        modules = payload['collectors']['typescript-coverage']['facts']['modules']
        self.assertEqual(['s/a.ts'], [module['path'] for module in modules])
        self.assertEqual([('s/b.ts', 'no-points')], [(note['path'], note['kind']) for note in payload['notes']])


if __name__ == '__main__':
    unittest.main()
