"""Coverage is a metric, not a gate (DR 068 G1, DYD-2355): the suite's verdict comes first.

A failed suite is the coverage row's verdict, exit 1, whatever the measurement did; a measurement that
fails after a passing suite is no report, exit 2. Split from test_coverage_metric.py by
responsibility; the shared fixtures are in coverage_metric_fixtures.py, and the statechart selection
stays in test_coverage_metric.py."""
import contextlib
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from coverage_case import case_directory
from coverage_metric_fixtures import ROOT, TOOLS, _Run, bounded_environment, child_environment
from test_coverage_metric import _STATECHART_SELECTION


def _reported(suite, returncode, failures=()):
    """A `_run_reported` stand-in: the measured command records suite exit `suite` (None: records
    nothing), as python_suite.py does, then the campaign exits `returncode` with `failures`."""
    def run(argv, _root, _env, config, _config_path):
        if suite is not None:
            (Path(config['output']) / 'suite.json').write_text(json.dumps({'exit': suite}), encoding='utf-8')
        return returncode, list(failures)
    return run


class SuiteVerdictFirstTests(unittest.TestCase):
    """A failed, skipped or unrun selected test is the verdict, exit 1, whatever the measurement did."""

    def test_a_failed_python_suite_wins_over_a_measurement_failure(self):
        """Job: contract: DR 068 G1, DYD-2355, a Python suite that failed while its measurement also
        failed exits 1 with the functional finding, never 2"""
        import gate_adapter
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            root = Path(folder).resolve() / 'repo'
            root.mkdir()
            (root / 'a.py').write_text('def f():\n    return 1\n', encoding='utf-8')
            run.write_inventory([{'path': 'a.py', 'language': 'python', 'role': 'target'}])
            with (mock.patch('python_platform.load_selection', return_value={}),
                  mock.patch('python_coverage._run_reported',
                             side_effect=_reported(1, 1, ['measurement startup failed']))):
                report = gate_adapter.collect_python_coverage(root, run.raw, run.inventory)
            exit_code, payload = run.publish('python', report)
        self.assertEqual(1, exit_code)
        self.assertEqual([('functional', 1)], [(item['gate'], item['child_exit']) for item in payload['findings']])


def _argument(argv, flag):
    return Path(argv[argv.index(flag) + 1])


class MeasurementCrashTests(unittest.TestCase):
    """A step that raises after a passing suite leaves no report, exit 2; after a failed suite, the
    failed tests still decide, exit 1."""

    @staticmethod
    def collected(stack, folder, patches):
        """The stack's published report when `patches` drive its collector; the inventory names one target."""
        import gate_adapter
        run = _Run(folder)
        target = {'path': 'DynaDocs.Tests/coverage/report.py', 'language': 'python', 'role': 'target'}
        run.inventory.write_text(json.dumps({'schema': 1, 'sources': [target], 'projects': [],
                                             'candidate': {'sourceFingerprint': 'f'}}), encoding='utf-8')
        with contextlib.ExitStack() as stack_patches:
            for patch in patches:
                stack_patches.enter_context(patch)
            report = gate_adapter.collected_coverage(ROOT, run.run, stack, run.inventory)
        return run.publish(stack, report)

    def crash_after_passing_suite(self, stack, folder):
        """Each collector's suite passes, then one of its measurement steps raises."""
        import gate_adapter
        crash = ValueError('measurement crashed')
        patches = {
            'python': [mock.patch('python_platform.load_selection', return_value={}),
                       mock.patch('python_coverage._run_reported', side_effect=_reported(0, 0)),
                       mock.patch('coverage.Coverage'),
                       mock.patch('python_coverage.combine_counters', side_effect=crash)],
            'node': [mock.patch('inventory.git_file_state', return_value=([], [])),
                     mock.patch('gate_collect.repository_inputs', return_value={'facts': {}, 'errors': []}),
                     mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=self.c8_passed)],
            'viewer': [mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=self.vitest_passed),
                       mock.patch.object(gate_adapter, '_walked_targets', side_effect=crash)],
            'statechart': [mock.patch('statechart_platform.native_platform', return_value='linux'),
                           mock.patch('statechart_platform.load_selection', return_value=_STATECHART_SELECTION),
                           mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=self.tap_passed),
                           mock.patch.object(gate_adapter, '_walked_targets', side_effect=crash)]}[stack]
        return self.collected(stack, folder, patches)

    def crash_after_failed_suite(self, stack, folder):
        """Each collector's suite fails, then a step after that verdict raises."""
        import gate_adapter
        crash = mock.patch.object(gate_adapter, '_raw_artifacts', side_effect=OSError('artifact unreadable'))
        patches = {
            'python': [mock.patch('python_platform.load_selection', return_value={}),
                       mock.patch('python_coverage._run_reported', side_effect=_reported(1, 1)), crash],
            'node': [mock.patch('inventory.git_file_state', return_value=([], [])),
                     mock.patch('gate_collect.repository_inputs', side_effect=OSError('inputs unreadable')),
                     mock.patch.object(gate_adapter, 'run_coverage_command', return_value=1)],
            'viewer': [mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=self.vitest_failed), crash],
            'statechart': [mock.patch('statechart_platform.native_platform', return_value='linux'),
                           mock.patch('statechart_platform.load_selection', return_value=_STATECHART_SELECTION),
                           mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=self.tap_failed),
                           crash]}[stack]
        return self.collected(stack, folder, patches)

    @staticmethod
    def c8_passed(argv, _cwd):
        _argument(argv, '--output').mkdir()
        return 0  # joined.json is missing, so reading it raises after the passing suite

    @staticmethod
    def vitest_failed(argv, _cwd):
        report = Path(next(item for item in argv if item.startswith('--outputFile.json=')).split('=', 1)[1])
        report.write_text(json.dumps({'numFailedTests': 1, 'numFailedTestSuites': 0, 'numTotalTests': 1,
                                      'testResults': [{'assertionResults': [{'status': 'failed', 'fullName': 'a'}]}]}),
                          encoding='utf-8')
        return 1

    @staticmethod
    def tap_failed(argv, _cwd):
        report = Path(next(item for item in argv if item.startswith('--test-reporter-destination=')
                           and item.endswith('suite.tap')).split('=', 1)[1])
        report.write_text('not ok 1 - a\n# tests 1\n# fail 1\n# cancelled 0\n# skipped 0\n', encoding='utf-8')
        return 1

    @staticmethod
    def vitest_passed(argv, _cwd):
        report = Path(next(item for item in argv if item.startswith('--outputFile.json=')).split('=', 1)[1])
        report.write_text(json.dumps({'numFailedTests': 0, 'numFailedTestSuites': 0, 'numTotalTests': 1,
                                      'testResults': []}), encoding='utf-8')
        return 0

    @staticmethod
    def tap_passed(argv, _cwd):
        report = Path(next(item for item in argv if item.startswith('--test-reporter-destination=')
                           and item.endswith('suite.tap')).split('=', 1)[1])
        report.write_text('# tests 1\n# fail 0\n# cancelled 0\n# skipped 0\n', encoding='utf-8')
        return 0

    def test_a_measurement_crash_after_a_passing_suite_produces_no_report(self):
        """Job: contract: DR 068 G1, DYD-2355, for every stack a measurement that raises after the suite
        passed exits 2 with the error and no finding: no report, never failed tests"""
        for stack in ('python', 'node', 'viewer', 'statechart'):
            with self.subTest(stack=stack), tempfile.TemporaryDirectory() as folder:
                exit_code, payload = self.crash_after_passing_suite(stack, folder)
                self.assertEqual(2, exit_code)
                self.assertEqual([], payload['findings'])
                self.assertTrue(payload['gaps'])

    def test_a_crash_after_a_failed_suite_still_exits_1(self):
        """Job: contract: DR 068 G1, DYD-2355, for every stack a step that raises after the suite failed
        keeps the failed tests: exit 1 with the functional finding beside the error"""
        for stack in ('python', 'node', 'viewer', 'statechart'):
            with self.subTest(stack=stack), tempfile.TemporaryDirectory() as folder:
                exit_code, payload = self.crash_after_failed_suite(stack, folder)
                self.assertEqual(1, exit_code, payload)
                self.assertEqual(['functional'], [finding['gate'] for finding in payload['findings']])
                self.assertTrue(payload['gaps'])

    @staticmethod
    def c8_campaign(suite, targets=('lib/a.js',)):
        """javascript_coverage.cjs over one target, its test command `node suite.js OUTPUT` running `suite`."""
        with case_directory() as folder:
            root, output = Path(folder).resolve() / 'repo', Path(folder).resolve() / 'out'
            (root / 'lib').mkdir(parents=True)
            (root / 'lib' / 'a.js').write_text('module.exports = 1;\n', encoding='utf-8')
            (root / 'suite.js').write_text(suite, encoding='utf-8')
            return subprocess.run(['node', str(TOOLS / 'javascript_coverage.cjs'), '--root', str(root),
                                   '--output', str(output), '--targets-json', json.dumps(list(targets)),
                                   '--command-json', json.dumps(['{node}', 'suite.js', str(output)])],
                                  capture_output=True, text=True, env=bounded_environment(folder))

    def test_a_c8_join_that_throws_after_a_passing_suite_exits_2(self):
        """Job: contract: DR 068 G1, DYD-2355, a c8 campaign whose suite passed and whose join throws
        exits 2, no report, never 1, which would read as failed tests"""
        campaign = self.c8_campaign('process.exitCode = 0;\n', ('lib/a.js', 'lib/a.js'))
        self.assertEqual(2, campaign.returncode, campaign.stderr)
        self.assertIn('outside the target inventory', campaign.stderr)

    def test_a_c8_report_failure_after_passing_tests_exits_2_and_failing_tests_still_exit_1(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2368, the c8 campaign takes the test command's own exit
        as its verdict: c8 failing to write its report after the tests passed is no report, exit 2,
        and a failing test command is still failed tests, exit 1"""
        breaks_report = ("require('fs').mkdirSync(require('path').join(process.argv[2], 'coverage-final.json'), "
                         "{ recursive: true });\n")
        campaign = self.c8_campaign(breaks_report)
        self.assertEqual(2, campaign.returncode, campaign.stderr)
        self.assertIn('after the tests passed', campaign.stderr)
        self.assertEqual(1, self.c8_campaign('process.exitCode = 1;\n').returncode)

    def test_a_python_measurement_exit_after_passing_tests_is_no_report(self):
        """Job: contract: DR 068 G1, DYD-2355, a measured Python process that exits 70 at shutdown, its
        measurement unreportable, after its suite recorded a pass exits 2 with no finding, never 1"""
        import gate_adapter
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([{'path': 'DynaDocs.Tests/coverage/report.py', 'language': 'python', 'role': 'target'}])
            with (mock.patch('python_platform.load_selection', return_value={}),
                  mock.patch('python_coverage._run_reported', side_effect=_reported(0, 70))):
                report = gate_adapter.collected_coverage(ROOT, run.run, 'python', run.inventory)
            exit_code, payload = run.publish('python', report)
        self.assertEqual(2, exit_code)
        self.assertEqual([], payload['findings'])
        self.assertIn('exited 70 with suite verdict passed', payload['gaps'][0]['message'])

    def test_the_python_suite_records_its_own_verdict(self):
        """Job: contract: DR 068 G1, DYD-2355, python_suite.py records exit 0 for a passing suite and exit 1
        for a failing one or one that ran no test, the verdict a later measurement exit cannot change"""
        cases = {'passes': ('def test_a(self): pass', 0), 'fails': ('def test_a(self): self.fail()', 1),
                 'runs nothing': ('pass', 1)}
        for name, (body, expected) in cases.items():
            with self.subTest(name), tempfile.TemporaryDirectory() as folder:
                tests, verdict = Path(folder) / 'tests', Path(folder) / 'suite.json'
                tests.mkdir()
                (tests / 'test_x.py').write_text(f'import unittest\nclass X(unittest.TestCase):\n    {body}\n',
                                                 encoding='utf-8')
                run = subprocess.run([sys.executable, '-m', 'python_suite', str(verdict), 'discover', '-s', str(tests),
                                      '-p', 'test_*.py'], cwd=TOOLS, capture_output=True, text=True,
                                     env=child_environment())
                self.assertEqual(expected, run.returncode, run.stderr)
                self.assertEqual({'exit': expected}, json.loads(verdict.read_text(encoding='utf-8')))



# The exit a suite wrapper carries a failure it could not record on: a contract between processes,
# so it is spelled here as the number python_suite.py and javascript_coverage.cjs exit with.
UNRECORDED_FAILURE = 3


class UnrecordedFailureTests(unittest.TestCase):
    """Failed tests whose verdict record cannot be written still reach the row as exit 1; a passing
    suite without its record is still no report, exit 2 (DYD-2498)."""

    def test_python_suite_carries_a_failure_it_cannot_record_on_its_exit(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2498, python_suite.py exits UNRECORDED_FAILURE when its
        tests failed and its verdict file cannot be written, and 0 when they passed"""
        for body, expected in (('def test_a(self): self.fail()', UNRECORDED_FAILURE), ('def test_a(self): pass', 0)):
            with self.subTest(body), tempfile.TemporaryDirectory() as folder:
                tests = Path(folder) / 'tests'
                tests.mkdir()
                (tests / 'test_x.py').write_text(f'import unittest\nclass X(unittest.TestCase):\n    {body}\n',
                                                 encoding='utf-8')
                run = subprocess.run([sys.executable, '-m', 'python_suite', str(Path(folder) / 'missing' / 'suite.json'),
                                      'discover', '-s', str(tests), '-p', 'test_*.py'],
                                     cwd=TOOLS, capture_output=True, text=True, env=child_environment())
                self.assertEqual(expected, run.returncode, run.stderr)
        import python_suite
        self.assertEqual(UNRECORDED_FAILURE, getattr(python_suite, 'UNRECORDED_FAILURE', None))

    def test_python_and_dotnet_report_a_failure_carried_on_the_exit_as_failed_tests(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2498, a Python suite that failed and exited
        UNRECORDED_FAILURE without a readable record exits 1 with the functional finding, never 2"""
        patches = {
            'python': [mock.patch('python_platform.load_selection', return_value={}),
                       mock.patch('python_coverage._run_reported', side_effect=_reported(None, UNRECORDED_FAILURE))]}
        for stack, stack_patches in patches.items():
            with self.subTest(stack=stack), tempfile.TemporaryDirectory() as folder:
                exit_code, payload = MeasurementCrashTests.collected(stack, folder, stack_patches)
                self.assertEqual(1, exit_code, payload)
                self.assertEqual(['functional'], [finding['gate'] for finding in payload['findings']])

    def test_viewer_and_statechart_rows_take_failed_tests_only_from_their_runners_record(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2501, a viewer or statechart runner that exits nonzero
        without a readable record, as vitest does when its JSON reporter cannot write after passing tests,
        produces no report, exit 2; a readable record of failed tests is exit 1"""
        import gate_adapter
        statechart = [mock.patch('statechart_platform.native_platform', return_value='linux'),
                      mock.patch('statechart_platform.load_selection', return_value=_STATECHART_SELECTION)]
        cases = [('viewer', [], mock.Mock(return_value=1), 2),
                 ('statechart', statechart, mock.Mock(return_value=1), 2),
                 ('statechart', statechart, mock.Mock(return_value=2), 2),
                 ('viewer', [], mock.Mock(side_effect=MeasurementCrashTests.vitest_failed), 1),
                 ('statechart', statechart, mock.Mock(side_effect=MeasurementCrashTests.tap_failed), 1)]
        for stack, patches, runner, expected in cases:
            with self.subTest(stack=stack, runner=runner), tempfile.TemporaryDirectory() as folder:
                exit_code, payload = MeasurementCrashTests.collected(
                    stack, folder, [*patches, mock.patch.object(gate_adapter, 'run_coverage_command', runner)])
                self.assertEqual(expected, exit_code, payload)
                self.assertEqual(['functional'] if expected == 1 else [],
                                 [finding['gate'] for finding in payload['findings']])

    def test_a_c8_test_command_that_cannot_record_its_failure_exits_1(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2498, a c8 test command that failed and whose verdict
        cannot be written exits 1; one that passed without its verdict exits 2"""
        blocks = ("const fs = require('fs'), path = require('path');\n"
                  "fs.mkdirSync(path.join(process.argv[2], 'suite.json'), { recursive: true });\n")
        failed = MeasurementCrashTests.c8_campaign(blocks + 'process.exitCode = 1;\n')
        self.assertEqual(1, failed.returncode, failed.stderr)
        self.assertEqual(2, MeasurementCrashTests.c8_campaign(blocks).returncode)


if __name__ == '__main__':
    unittest.main()
