"""The `dotnet` coverage row's exit and report, from the campaign's evidence.

Each row drives gate_adapter.collected_coverage for the `dotnet` stack and publishes the report as
the adapter does. The isolated campaign (run_tests.py --assurance-output) is faked at
run_coverage_command: the fake checks it was asked for exactly that command and leaves the evidence a
campaign leaves. Platform selection belongs to dotnet_platform (DYD-3379) and is held at Linux.

Spec: the `dotnet` row and "Coverage is a metric, never a gate" in
dydo/reference/coverage-tools-coverage.md; the C# campaign paragraph of
dydo/reference/coverage-tools-provisioning.md; DR 068 G1 as amended by DYD-2355."""
import contextlib
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
ROOT = TOOLS.parents[1]
CANDIDATE = {'commit': 'c0ffee', 'dirty': False, 'sourceFingerprint': 'f'}
PROJECT = {'path': 'P.csproj', 'compile': ['src/A.cs', 'src/B.cs'], 'testProject': False, 'assembly': 'bin/P.dll'}


class Row:
    """One adapter run directory, its inventory, and the evidence the fake campaign leaves."""

    def __init__(self, test, sources=(), projects=()):
        folder = tempfile.TemporaryDirectory()
        test.addCleanup(folder.cleanup)
        self.output = Path(folder.name).resolve() / 'results'
        self.run = self.output / 'assurance' / 'run-1'
        self.run.mkdir(parents=True)
        self.inventory = self.run / 'inventory.json'
        self.inventory.write_text(json.dumps({'schema': 1, 'projects': list(projects), 'sources': [
            {'path': path, 'language': 'cs', 'role': 'target'} for path in sources]}), encoding='utf-8')

    def collect(self, child, subject=None, joined=None, identities=None, stdout=None, commands=None,
                platform='linux'):
        """The published row when the campaign exits `child`, its suite recorded `subject` (None: no
        record), and it left `joined`, `identities`, the runner's `stdout` and `commands`."""
        import gate_adapter
        calls = []

        def campaign(argv, cwd):
            raw = Path(argv[3])
            if (argv[:3] != [sys.executable, str(ROOT / 'DynaDocs.Tests/coverage/run_tests.py'), '--assurance-output']
                    or len(argv) != 4 or Path(cwd) != ROOT or raw.exists()):
                raise AssertionError(f'not the isolated campaign command: {argv} in {cwd}')
            calls.append(argv)
            evidence = raw / 'raw'
            evidence.mkdir(parents=True)
            if subject is not None:
                (evidence / 'subject.json').write_text(json.dumps({'exit': subject}), encoding='utf-8')
            for name, value in (('joined.json', joined), ('commands.json', commands)):
                if value is not None:
                    (evidence / name).write_text(json.dumps(value), encoding='utf-8')
            if stdout is not None:
                (evidence / 'altcover-runner.stdout').write_text(stdout, encoding='utf-8')
            if identities is not None:
                (raw / 'identities.json').write_text(json.dumps({'campaign': identities}), encoding='utf-8')
            return child

        def scope(_root, modules, _files, scoped_platform, _selection):
            if modules != joined['modules'] or scoped_platform != platform:
                raise AssertionError('scope must partition the unpartitioned join for this platform')
            return modules, {'schema': 1, 'platform': platform}

        patches = [mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=campaign),
                   mock.patch('dotnet_platform.native_platform', return_value=platform),
                   mock.patch('dotnet_platform.load_selection', return_value={}),
                   mock.patch('dotnet_platform.discover_windows_tests', return_value={}),
                   mock.patch('dotnet_platform.read_source_files', return_value=[]),
                   mock.patch('dotnet_platform.scope', side_effect=scope)]
        with contextlib.ExitStack() as stack:
            for patch in patches:
                stack.enter_context(patch)
            report = gate_adapter.collected_coverage(ROOT, self.run, 'dotnet', self.inventory)
        if len(calls) != 1:
            raise AssertionError(f'the campaign ran {len(calls)} times')
        summary = self.output / 'adapters' / 'dotnet-coverage.json'
        exit_code = gate_adapter.publish(summary, self.run, 'dotnet', 'coverage', report, CANDIDATE, self.inventory)
        return exit_code, json.loads(summary.read_text(encoding='utf-8'))


def joined(*targets):
    modules = [module for target in targets for module in target['modules']]
    return {'schema': 1, 'targets': list(targets), 'modules': modules}


def target(*paths):
    return {'project': 'P.csproj', 'assembly': 'P', 'modules': [
        {'path': path, 'language': 'cs', 'executable': True, 'lines': {'1': 1}, 'branches': {},
         'methods': [{'id': f'{path}::M', 'cc': 1, 'cognitive': 0, 'parameters': 0, 'covered': 1, 'total': 1,
                      'constructor': False, 'line': 1}], 'body_owners': []} for path in paths]}


def gates(payload):
    return [finding['gate'] for finding in payload['findings']]


class DotnetRowExitTests(unittest.TestCase):

    def test_the_row_exit_follows_the_suite_record_not_the_runner(self):
        """Job: contract: coverage-tools-coverage `dotnet` row; trap: DYD-2495, DYD-2498, a recorded
        failure is exit 1 with the functional finding; a failed runner after a recorded pass, or no
        record, is no report, exit 2; a failure carried on exit 3 without a record is exit 1"""
        cases = {'passed, measured': (0, 0, 0), 'recorded failed tests': (1, 1, 1),
                 'collection failed after passing tests': (1, 0, 2), 'runner failed, no record': (1, None, 2),
                 'campaign incomplete, no record': (2, None, 2), 'runner passed, no record': (0, None, 2),
                 'failure carried on the exit': (3, None, 1)}
        for name, (child, subject, expected) in cases.items():
            with self.subTest(name):
                exit_code, payload = Row(self).collect(child, subject, joined=joined())
                self.assertEqual(expected, exit_code, payload)
                self.assertEqual(['functional'] if expected == 1 else [], gates(payload))
                self.assertEqual(expected == 2, bool(payload['gaps']))

    def test_a_recorded_failure_keeps_its_verdict_when_the_runner_reports_unconfirmed_cleanup(self):
        """Job: trap: DYD-2355, a campaign that completed with failed tests stays exit 1 with the functional
        finding when run_tests.py exits 2 for its own unconfirmed cleanup"""
        identities = {'complete': True, 'cleanup_confirmed': True, 'subject_status': 1}
        exit_code, payload = Row(self).collect(2, 1, identities=identities)
        self.assertEqual(1, exit_code, payload)
        self.assertEqual([('functional', 1)], [(item['gate'], item['child_exit']) for item in payload['findings']])

    def test_an_incomplete_campaign_reports_what_identities_json_records(self):
        """Job: contract: coverage-tools-provisioning, C# campaign paragraph, exit 2 reports `native
        campaign incomplete`; a complete, confirmed campaign is `runner_cleanup_unconfirmed`, otherwise
        the failure identities.json records, or no diagnosis"""
        cases = {'runner cleanup': ({'complete': True, 'cleanup_confirmed': True, 'subject_status': 0},
                                    'runner_cleanup_unconfirmed'),
                 'recorded failure': ({'complete': False, 'cleanup_confirmed': True, 'subject_status': 0,
                                       'failure_category': 'fixture_leak', 'error_message': 'fixture'}, 'fixture_leak'),
                 'no identities.json': (None, None)}
        for name, (identities, category) in cases.items():
            with self.subTest(name):
                exit_code, payload = Row(self).collect(2, 0, identities=identities)
                self.assertEqual(2, exit_code, payload)
                [gap] = payload['gaps']
                self.assertTrue(gap['message'].startswith('native campaign incomplete'), gap)
                self.assertEqual(category, gap.get('failureCategory'))
                self.assertEqual([], payload['findings'])

    def test_a_step_that_raises_keeps_a_failed_suite_and_otherwise_leaves_no_report(self):
        """Job: trap: DYD-2355 MeasurementCrashTests, a step that raises after the suite passed is exit 2
        with no finding; after the suite failed, the functional finding stays, exit 1"""
        unreadable = [{'name': 'altcover-runner', 'exit': 0}]  # names no streams, so reading it raises
        for subject, expected in ((0, 2), (1, 1)):
            with self.subTest(subject=subject):
                exit_code, payload = Row(self).collect(subject, subject, joined=joined(), commands=unreadable)
                self.assertEqual(expected, exit_code, payload)
                self.assertEqual(['functional'] if expected == 1 else [], gates(payload))
                self.assertTrue(payload['gaps'])

    def test_a_skipped_selected_windows_test_fails_the_row(self):
        """Job: trap: DR 068 amendment 2026-11-18, DYD-2355, a selected Windows .NET test that was skipped
        fails the row with exit 1"""
        exit_code, payload = Row(self).collect(
            0, 0, joined=joined(), platform='windows',
            stdout='Passed! - Failed: 0, Passed: 1, Skipped: 1, Total: 2\n')
        self.assertEqual(1, exit_code, payload)
        self.assertEqual(['functional'], gates(payload))


class DotnetRowNotesTests(unittest.TestCase):

    def test_inventory_sources_the_campaign_did_not_measure_are_notes_and_exit_0(self):
        """Job: contract: coverage-tools-coverage "Coverage is a metric, never a gate", DR 068 G1, an
        inventory target source or assembly the campaign did not measure is a note naming it, exit 0"""
        cases = {'source absent': (joined(target('src/A.cs')), ['src/B.cs']),
                 'assembly absent': (joined(), ['src/A.cs', 'src/B.cs'])}
        for name, (measured, missing) in cases.items():
            with self.subTest(name):
                row = Row(self, sources=['src/A.cs', 'src/B.cs'], projects=[PROJECT])
                exit_code, payload = row.collect(0, 0, joined=measured)
                self.assertEqual(0, exit_code, payload)
                self.assertEqual([('P.csproj', missing)], [(note['project'], note['sources'])
                                                         for note in payload['notes']])

    def test_test_project_sources_are_never_absent(self):
        """Job: contract: coverage-tools-coverage "Coverage is a metric, never a gate", a test project's
        sources are not coverage targets, so the campaign not measuring them is no note"""
        project = {**PROJECT, 'testProject': True}
        row = Row(self, sources=['src/A.cs', 'src/B.cs'], projects=[project])
        exit_code, payload = row.collect(0, 0, joined=joined())
        self.assertEqual(0, exit_code, payload)
        self.assertEqual([], payload['notes'])


if __name__ == '__main__':
    unittest.main()
