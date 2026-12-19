"""Coverage is a metric, not a gate (DR 068 G1, DYD-2355).

`report coverage` measures it and `gate coverage` stays its alias through 4.0.0. A coverage row exits 1
only when its own tests fail and 2 only when it produces no report: unreached code, unmeasurable
files, sources absent from the campaign, modules without points and the static row's cognitive and
parameter limits all land in the report with exit 0. A platform union refuses only reports of
different commits; failed tests and a missing, partial or gapped platform report are notes. In the
manual Coverage workflow each leg's plain test step decides its job, never its coverage report."""
import json
import os
import re
import runpy
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
ROOT = TOOLS.parents[1]
CANDIDATE = {'commit': 'c0ffee', 'dirty': False, 'sourceFingerprint': 'f'}


def _module(path, cognitive=1, lines=None, methods=None):
    lines = {'1': 1, '2': 0} if lines is None else lines
    if methods is None:
        methods = [{'id': f'{path}::f', 'cc': 1, 'cognitive': cognitive, 'parameters': 1,
                    'covered': 1, 'total': 2, 'constructor': False}]
    return {'path': path, 'language': 'javascript', 'executable': True,
            'lines': lines, 'branches': {}, 'methods': methods}


class _Run:
    """An adapter run directory laid out as gate_adapter.main lays it out."""

    def __init__(self, folder):
        self.output = Path(folder) / 'results'
        self.run = self.output / 'assurance' / 'run-1'
        self.run.mkdir(parents=True)
        self.raw = self.run / 'raw-1'
        self.inventory = self.run / 'inventory.json'

    def write_inventory(self, sources, projects=()):
        self.inventory.write_text(json.dumps({'schema': 1, 'sources': sources, 'projects': list(projects)}),
                                  encoding='utf-8')

    def publish(self, stack, report):
        from gate_adapter import publish
        summary = self.output / 'adapters' / f'{stack}-coverage.json'
        exit_code = publish(summary, self.run, stack, 'coverage', report, CANDIDATE, self.inventory)
        return exit_code, json.loads(summary.read_text(encoding='utf-8'))


def _node_report(run, sources, modules):
    """The node collector's report, its campaign measuring `modules` and passing its suite."""
    import gate_adapter
    run.write_inventory([{'path': path, 'language': 'javascript', 'role': 'target'} for path in sources])

    def campaign(_argv, _cwd):
        run.raw.mkdir()
        (run.raw / 'joined.json').write_text(json.dumps({'modules': modules}), encoding='utf-8')
        return 0

    with (mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=campaign),
          mock.patch('inventory.git_file_state', return_value=([], [])),
          mock.patch('gate_collect.repository_inputs', return_value={'facts': {}, 'errors': []})):
        return gate_adapter.collect_node_coverage(ROOT, run.raw, run.inventory, 'f')


def _workflow_steps(path):
    """Each job's steps in a GitHub workflow, as {key: value} at the step's own level. A block value
    (`run: |`, `with:`) keeps its deeper lines joined by spaces. Comments and blank lines are skipped."""
    jobs, job, step, key = {}, None, None, None
    lines = path.read_text(encoding='utf-8').splitlines()
    for line in lines[lines.index('jobs:') + 1:]:
        if not line.strip() or line.lstrip().startswith('#'):
            continue
        if re.fullmatch(r'  [\w-]+:', line):
            job, step = jobs.setdefault(line.strip()[:-1], []), None
            continue
        entry = re.fullmatch(r'      (- |  )([\w-]+):(.*)', line)
        if entry and (entry[1] == '- ' or step is not None):
            if entry[1] == '- ':
                step = {}
                job.append(step)
            key = entry[2]
            step[key] = entry[3].strip()
        elif line.startswith('    ') and not line.startswith('      '):
            step = None  # A job-level key such as `steps:` or `needs:` ends the step before it.
        elif step is not None and line.startswith('          '):
            step[key] = f'{step[key]} {line.strip()}'.strip()
    return jobs


def _job_keys(text):
    """Each job's own one-line keys, such as `timeout-minutes`, read below its `  name:` line."""
    jobs, job = {}, None
    for line in text.splitlines():
        header = re.fullmatch(r'  ([\w-]+):', line)
        if header:
            job = jobs.setdefault(header[1], {})
        entry = re.fullmatch(r'    ([\w-]+): (\S.*)', line)
        if entry and job is not None:
            job[entry[1]] = entry[2]
    return jobs


class CoverageWorkflowTests(unittest.TestCase):
    """The manual Coverage workflow: a plain test step decides each leg; coverage informs, never decides."""
    WORKFLOW = ROOT / '.github/workflows/coverage.yml'
    LEGS = {'python-coverage': ('python', ('linux', 'windows')),
            'statechart-coverage': ('statechart', ('linux', 'windows')),
            'dotnet-coverage': ('dotnet', ('linux', 'windows')),
            'viewer-coverage': ('viewer', ('linux',))}

    @staticmethod
    def runs_on(step, platform):
        condition = step.get('if', '')
        return 'matrix.platform' not in condition or f"matrix.platform == '{platform}'" in condition

    @staticmethod
    def is_test_step(step, stack):
        run = step.get('run', '')
        return (f'gap_check.py test --stack {stack}' in run
                or stack == 'statechart' and 'statechart_windows_tests.py' in run
                or step.get('name') == 'Require every selected Windows .NET test to pass')

    def test_each_leg_is_decided_by_its_test_step_and_never_by_its_coverage_report(self):
        """Job: contract: DR 068 G1, DYD-2355, every leg runs its stack's tests through the facade's
        test step on each platform, without continue-on-error, then runs report coverage with
        continue-on-error and uploads whatever it produced"""
        jobs = _workflow_steps(self.WORKFLOW)
        self.assertFalse([step for steps in jobs.values() for step in steps
                          if 'coverage_leg.py' in ' '.join(step.values())])
        for job, (stack, platforms) in self.LEGS.items():
            with self.subTest(job=job):
                self.assert_leg(jobs[job], stack, platforms)

    def assert_leg(self, steps, stack, platforms):
        """Each platform's test steps decide; then one report step that continues on error, then one upload."""
        reports = [index for index, step in enumerate(steps)
                   if f'gap_check.py report coverage --stack {stack}' in step.get('run', '')]
        self.assertEqual(1, len(reports))
        report = reports[0]
        self.assertEqual('true', steps[report].get('continue-on-error'))
        tests = [step for step in steps[:report] if self.is_test_step(step, stack)]
        self.assertEqual([], [platform for platform in platforms
                              if not any(self.runs_on(step, platform) for step in tests)])
        self.assertEqual([], [step['name'] for step in tests if 'continue-on-error' in step])
        uploads = [step for step in steps[report + 1:] if step.get('uses', '').startswith('actions/upload-artifact')]
        self.assertEqual(['always()'], [step.get('if') for step in uploads])

    def test_a_hung_coverage_report_ends_only_its_own_step(self):
        """Job: contract: DR 068 G1, DYD-2355, every leg's report coverage step continues on error under
        its own timeout, at least the facade's coverage row deadline (Windows Python's included), and the
        leg job's timeout exceeds that step's plus the test row's deadline, so the uploads after it run"""
        facade = runpy.run_path(str(TOOLS / 'gap_check.py'))
        cleanup = facade['CLEANUP_SECONDS']
        test_row = (facade['EXECUTION_SECONDS_MAXIMUM'] + cleanup) / 60
        text = self.WORKFLOW.read_text(encoding='utf-8')
        jobs = _workflow_steps(self.WORKFLOW)
        for job, (stack, _) in self.LEGS.items():
            with self.subTest(job=job):
                row = facade['WINDOWS_PYTHON_COVERAGE_SECONDS'] if stack == 'python' else facade['EXECUTION_SECONDS_MAXIMUM']
                report = next(step for step in jobs[job] if 'gap_check.py report coverage' in step.get('run', ''))
                self.assertEqual('true', report.get('continue-on-error'))
                step_limit = int(report.get('timeout-minutes', '0'))
                self.assertGreater(step_limit, (row + cleanup) / 60)
                job_limit = int(_job_keys(text)[job]['timeout-minutes'])
                self.assertGreaterEqual(job_limit, step_limit + test_row + 15, 'setup and uploads need room')

    def test_the_windows_legs_run_their_selected_tests_and_require_each_to_pass(self):
        """Job: contract: DR 068 G1, DR 068 amendment 2026-11-18, DYD-2355, the Windows .NET leg runs
        its selection through the facade's test step and requires every selected test to run and pass;
        the Windows statechart leg runs ci.yml's selected-by-name check"""
        jobs = _workflow_steps(self.WORKFLOW)
        dotnet = [step for step in jobs['dotnet-coverage'] if self.runs_on(step, 'windows')
                  and self.is_test_step(step, 'dotnet')]
        self.assertEqual(['Selected Windows .NET tests', 'Require every selected Windows .NET test to pass'],
                         [step['name'] for step in dotnet])
        self.assertIn('gap_check.py test --stack dotnet -- --filter "$WINDOWS_FILTER"', dotnet[0]['run'])
        self.assertEqual('${{ steps.preflight.outputs.filter }}', dotnet[0]['env'].split('WINDOWS_FILTER: ')[1])
        self.assertIn("matrix.platform == 'windows'", dotnet[1]['if'])
        self.assertIn('!cancelled()', dotnet[1]['if'])
        preflight = next(step for step in jobs['dotnet-coverage'] if step.get('id') == 'preflight')
        self.assertIn("output.write(f'filter={windows_filter(selection)}\\n')", preflight['run'])
        trx = 'DynaDocs.Tests/coverage/results/dotnet-tests-windows'
        self.assertIn(trx, dotnet[0]['run'])
        self.assertIn(f"{trx}/dotnet-tests-windows.trx", dotnet[1]['run'])
        name = 'Selected Windows statechart tests, checked by name'
        ci = next(step for step in _workflow_steps(ROOT / '.github/workflows/ci.yml')['statechart-tests']
                  if step.get('name') == name)
        statechart = next(step for step in jobs['statechart-coverage'] if step.get('name') == name)
        self.assertEqual((ci['if'], ci['run']), (statechart['if'], statechart['run']))

    def test_the_viewer_leg_never_fails_on_a_missing_coverage_artifact(self):
        """Job: contract: DR 068 G1, DYD-2355, the viewer leg uploads its evidence without requiring a
        coverage directory, so a passing suite that wrote none does not turn the job red"""
        uploads = [step for step in _workflow_steps(self.WORKFLOW)['viewer-coverage']
                   if 'name: viewer-coverage' in step.get('with', '')]
        self.assertEqual(1, len(uploads))
        self.assertIn('if-no-files-found: warn', uploads[0]['with'])
        self.assertNotIn('path: viewer/coverage', uploads[0]['with'])

    def test_printing_a_report_that_measured_nothing_does_not_crash(self):
        """Job: contract: DR 068 G1, DYD-2355, the print step renders a leg's exit-2 summary"""
        from report import render
        summary = {'stack': 'python', 'gate': 'coverage', 'exitCode': 2, 'measurementComplete': False,
                   'collectors': {'tools': {'interpreters': {}}, 'commands': []}, 'findings': [],
                   'gaps': [{'message': 'campaign incomplete'}], 'notes': []}
        self.assertIn('gap: <collector>: campaign incomplete', render(summary))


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
                                   'a.test.cjs'], capture_output=True, text=True)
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
