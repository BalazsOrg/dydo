"""What knip cannot see: the files other programs load by path, and the exports they read from them."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import gate_knip
from workflow_fixtures import ROOT

VIEW = 'statechart/captain/view.mjs'
CORPUS_VIEW = 'skills/engineering/statechart/scripts/test/corpus/Login/view.mjs'


class LoadedByPathTests(unittest.TestCase):
    def test_a_view_is_an_entry_and_a_file_beside_it_is_not(self):
        """Job: contract: coverage-tools-statics.md, a file another program loads by path is an entry of the graph."""
        beside = 'statechart/captain/helper.mjs'
        model = gate_knip.workspace_model(ROOT, [VIEW, beside, CORPUS_VIEW])
        root = model['config']['workspaces'][gate_knip.PACKAGE_ROOTS['.']]
        self.assertEqual(sorted([VIEW, CORPUS_VIEW]), sorted(root['entry']))
        self.assertIn(beside, root['project'])

    def test_every_listed_entry_exists(self):
        """Job: trap: DYD-3706, a listed file that moved leaves its successor reported and the list stale."""
        packages = [ROOT / folder for folder in gate_knip.PACKAGE_ROOTS]
        repository = {'js_metrics.cjs', 'js_runtime.cjs', 'js_loader.mjs', 'test_discovery.cjs', 'install.js',
                      'bin/dydo', 'bin/dydo.cjs', 'knip_reporter.mjs', 'setup-skills.mjs'}
        for entry in gate_knip.HOST_ENTRIES - repository:
            with self.subTest(entry=entry):
                self.assertTrue(any((folder / entry).is_file() for folder in packages))

    def test_only_the_names_a_loader_reads_are_held(self):
        """Job: trap: DYD-3706, holding every export of a loaded file would hide a dead one."""
        def finding(path, name, gate='knip-exports'):
            return {'gate': gate, 'path': path, 'diagnostic': {'name': name}}
        coverage = 'DynaDocs.Tests/coverage/javascript_coverage.cjs'
        for held in (finding(VIEW, 'step'), finding(coverage, 'join')):
            self.assertTrue(gate_knip.read_by_name(held), held)
        for judged in (finding(VIEW, 'helper'), finding(VIEW, 'step', 'knip-files'), finding(coverage, 'step'),
                       finding('npm/lib/download.js', 'state'), finding('statechart/view.mjs', 'state')):
            self.assertFalse(gate_knip.read_by_name(judged), judged)

    def test_the_report_holds_what_a_loader_reads_and_judges_the_rest(self):
        """Job: trap: DYD-3779, the rule held nothing once the report stopped applying it."""
        def export(name):
            return {'name': name, 'line': 1, 'col': 1, 'pos': 0}
        model = gate_knip.workspace_model(ROOT, [VIEW])
        issue = {kind: [] for kind in gate_knip.ISSUES}
        rows = [{'issues': [{**issue, 'file': '../../' + VIEW, 'exports': [export('step'), export('helper')]}]},
                {'kind': 'measurement', 'includedWorkspaceDirs': [str(ROOT / folder) for folder in model['packages']],
                 'counters': {**{kind: 0 for kind in gate_knip.ISSUES}, 'exports': 2, 'total': 1, 'processed': 1}}]
        report = gate_knip.normalize_report(ROOT, model, rows)
        self.assertEqual([], report['errors'])
        self.assertEqual(['helper'], [row['diagnostic']['name'] for row in report['findings']])
        self.assertEqual(['step'], [row['diagnostic']['name'] for row in report['facts']['readByName']])


if __name__ == '__main__':
    unittest.main()
