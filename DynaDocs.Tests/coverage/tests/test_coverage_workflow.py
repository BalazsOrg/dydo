"""The manual Coverage workflow, read as GitHub reads it: a leg's tests decide it, its coverage report never does."""
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
WORKFLOW = ROOT / '.github/workflows/coverage.yml'
CI = ROOT / '.github/workflows/ci.yml'

# Each native leg and the stack whose tests it runs; each union job and the leg it combines.
LEGS = {'python-coverage': 'python', 'statechart-coverage': 'statechart',
        'dotnet-coverage': 'dotnet', 'viewer-coverage': 'viewer'}
UNIONS = {'python-coverage-union': 'python-coverage', 'statechart-coverage-union': 'statechart-coverage',
          'dotnet-coverage-union': 'dotnet-coverage'}
# coverage-tools-running: a row's deadline is 1800 s of execution plus 30 s of cleanup; Windows Python
# coverage alone gets 2700 s of execution.
ROW_SECONDS = 1800 + 30
WINDOWS_PYTHON_COVERAGE_SECONDS = 2700 + 30


def _content(raw):
    return raw.split(' #', 1)[0].rstrip() if not raw.lstrip().startswith(('|', '>')) else raw.rstrip()


class _Yaml:
    """The block YAML a workflow uses: mappings, sequences, `|` and `>` scalars, comments. Anything else
    is refused, so a row never reads a shape it does not understand."""

    def __init__(self, text):
        self.lines = text.splitlines()
        self.index = 0

    def skip(self):
        while self.index < len(self.lines) and (not self.lines[self.index].strip()
                                                or self.lines[self.index].lstrip().startswith('#')):
            self.index += 1
        return self.index < len(self.lines)

    def indent(self):
        line = self.lines[self.index]
        if '\t' in line[:len(line) - len(line.lstrip())]:
            raise ValueError(f'a tab indents line {self.index + 1}')
        return len(line) - len(line.lstrip(' '))

    def node(self, indent):
        if not self.skip() or self.indent() < indent:
            return None
        here = self.indent()
        if self.lines[self.index].lstrip().startswith('- '):
            return self.sequence(here)
        return self.mapping(here)

    def sequence(self, indent):
        items = []
        while self.skip() and self.indent() == indent and self.lines[self.index].lstrip().startswith('- '):
            rest = self.lines[self.index][indent + 2:]
            if re.match(r'[\w-]+:( |$)', rest):
                self.lines[self.index] = ' ' * (indent + 2) + rest
                items.append(self.mapping(indent + 2))
            else:
                items.append(_scalar(rest))
                self.index += 1
        return items

    def mapping(self, indent):
        result = {}
        while self.skip() and self.indent() == indent and not self.lines[self.index].lstrip().startswith('- '):
            entry = re.fullmatch(r'([\w./-]+):(?: (.*))?', self.lines[self.index].strip())
            if not entry:
                raise ValueError(f'line {self.index + 1} is no mapping entry: {self.lines[self.index]!r}')
            self.index += 1
            value = _content(entry[2] or '')
            if value[:1] in ('|', '>'):
                result[entry[1]] = self.block(indent, folded=value[0] == '>')
            elif value:
                result[entry[1]] = _scalar(value)
            else:
                result[entry[1]] = self.node(indent if self.skip() and self.lines[self.index].lstrip()
                                             .startswith('- ') else indent + 1)
        return result

    def block(self, indent, folded):
        body = []
        while self.index < len(self.lines) and (not self.lines[self.index].strip() or self.indent() > indent):
            body.append(self.lines[self.index].strip())
            self.index += 1
        while body and not body[-1]:
            body.pop()
        return (' ' if folded else '\n').join(body)


def _scalar(value):
    value = value.strip()
    if len(value) > 1 and value[0] == value[-1] and value[0] in '\'"':
        return value[1:-1]
    return value


def _jobs(path):
    return _Yaml(path.read_text(encoding='utf-8')).node(0)['jobs']


def _platforms(job):
    include = (job.get('strategy') or {}).get('matrix', {}).get('include')
    return [entry['platform'] for entry in include] if include else ['linux']


def _runs_on(step, platform):
    condition = step.get('if', '')
    return 'matrix.platform' not in condition or f"matrix.platform == '{platform}'" in condition


def _report(steps, stack):
    reports = [index for index, step in enumerate(steps)
               if f'gap_check.py report coverage --stack {stack}' in step.get('run', '')]
    if len(reports) != 1:
        raise AssertionError(f'{stack}: {len(reports)} report coverage steps, expected exactly one')
    return reports[0]


def _deciding(step, stack):
    run = step.get('run', '')
    return f'gap_check.py test --stack {stack}' in run or stack == 'statechart' and 'statechart_windows_tests.py' in run


def _bare_environment():
    return {'SYSTEMROOT': os.environ['SYSTEMROOT']} if sys.platform == 'win32' else {}


class CoverageWorkflowTests(unittest.TestCase):

    def test_each_leg_is_decided_by_its_own_tests_on_every_platform(self):
        """Job: contract: DR 068 amendment 2026-11-18 (all selected tests pass) and amendment 2026-12-09 rule 3
        (only failed tests turn a job red), each leg runs its stack's tests before its report on every
        platform it runs on, and no such step continues on error"""
        jobs = _jobs(WORKFLOW)
        for name, stack in LEGS.items():
            steps = jobs[name]['steps']
            before = steps[:_report(steps, stack)]
            for platform in _platforms(jobs[name]):
                with self.subTest(leg=name, platform=platform):
                    deciding = [step for step in before if _deciding(step, stack) and _runs_on(step, platform)]
                    self.assertTrue(deciding, f'no test step decides {name} on {platform}')
                    self.assertEqual([], [step.get('name') for step in deciding if 'continue-on-error' in step])

    def test_the_coverage_report_never_decides_a_leg(self):
        """Job: contract: DR 068 amendment 2026-12-09 rules 2 and 3, a missing, partial or gapped report is a
        note: the leg's one report step continues on error, and every step after it still runs when a test
        failed"""
        jobs = _jobs(WORKFLOW)
        for name, stack in LEGS.items():
            with self.subTest(leg=name):
                steps = jobs[name]['steps']
                report = _report(steps, stack)
                self.assertEqual('true', steps[report].get('continue-on-error'))
                self.assertEqual([], [step.get('name') for step in steps[report + 1:]
                                      if 'always()' not in step.get('if', '')])

    def test_a_hung_coverage_report_ends_only_its_own_step(self):
        """Job: contract: coverage-tools-running row deadlines, each report step's own limit outlasts the
        facade's coverage row deadline on every platform the leg runs, and the job's limit outlasts that
        step plus the test row's deadline, so the uploads after it still run"""
        jobs = _jobs(WORKFLOW)
        for name, stack in LEGS.items():
            with self.subTest(leg=name):
                job = jobs[name]
                report = job['steps'][_report(job['steps'], stack)]
                windows_python = stack == 'python' and 'windows' in _platforms(job)
                deadline = WINDOWS_PYTHON_COVERAGE_SECONDS if windows_python else ROW_SECONDS
                step_seconds = int(report.get('timeout-minutes', '0')) * 60
                self.assertGreater(step_seconds, deadline)
                self.assertGreater(int(job['timeout-minutes']) * 60, step_seconds + ROW_SECONDS)

    def test_every_union_job_runs_whatever_its_legs_concluded(self):
        """Job: contract: coverage-tools-platforms and DR 068 amendment 2026-12-09 rule 3, each union job
        always runs after its leg, records the native jobs' result in native-job-result.txt and uploads
        its evidence whatever happened before"""
        jobs = _jobs(WORKFLOW)
        for name, leg in UNIONS.items():
            with self.subTest(union=name):
                job = jobs[name]
                self.assertEqual(leg, job['needs'])
                self.assertIn('always()', job.get('if', ''))
                recorded = [step for step in job['steps'] if 'native-job-result.txt' in step.get('run', '')]
                self.assertEqual(['always()'], [step.get('if') for step in recorded])
                uploads = [step for step in job['steps'] if step.get('uses', '').startswith('actions/upload-artifact')]
                self.assertTrue(uploads)
                self.assertEqual([], [step.get('name') for step in uploads if 'always()' not in step.get('if', '')])

    def test_the_windows_dotnet_leg_requires_every_selected_test_to_pass(self):
        """Job: contract: DR 068 amendment 2026-11-18, all selected tests pass: on Windows the .NET leg runs
        its selection through the facade, then a Windows step that does not continue on error reads that
        run's own TRX"""
        steps = _jobs(WORKFLOW)['dotnet-coverage']['steps']
        selected = [index for index, step in enumerate(steps)
                    if _deciding(step, 'dotnet') and _runs_on(step, 'windows') and '--filter' in step['run']]
        self.assertEqual(1, len(selected))
        trx = re.search(r'LogFileName=([^\'";\s]+\.trx)', steps[selected[0]]['run'])
        self.assertIsNotNone(trx, 'the selected Windows run writes no TRX')
        checks = [step for step in steps[selected[0] + 1:]
                  if trx[1] in step.get('run', '') and _runs_on(step, 'windows') and not _runs_on(step, 'linux')]
        self.assertEqual(1, len(checks))
        self.assertNotIn('continue-on-error', checks[0])

    def test_the_windows_statechart_leg_runs_cis_selected_by_name_check(self):
        """Job: contract: coverage-tools-running, the statechart coverage leg runs the same selected-by-name
        Windows check as CI's statechart-tests job, under the same condition"""
        def check(path, job):
            steps = [step for step in _jobs(path)[job]['steps'] if 'statechart_windows_tests.py' in step.get('run', '')]
            self.assertEqual(1, len(steps), f'{path.name} {job}')
            return steps[0]['if'], steps[0]['run']

        self.assertEqual(check(CI, 'statechart-tests'), check(WORKFLOW, 'statechart-coverage'))

    def test_the_viewer_leg_uploads_its_evidence_without_a_coverage_report(self):
        """Job: contract: DR 068 amendment 2026-12-09 rule 3, a missing report is a note: the viewer leg's
        upload never fails for want of files"""
        uploads = [step for step in _jobs(WORKFLOW)['viewer-coverage']['steps']
                   if step.get('uses', '').startswith('actions/upload-artifact')]
        self.assertEqual(1, len(uploads))
        self.assertNotEqual('error', uploads[0]['with'].get('if-no-files-found', 'warn'))

    def test_each_print_step_shows_a_report_that_measured_nothing(self):
        """Job: contract: DR 068 amendment 2026-12-09 rule 2, a run that produced no report is exit 2 with its
        gap, and each leg's print step renders it with its gap shown, and continues on error whatever exit
        the summary carries"""
        summary = {'stack': 'python', 'gate': 'coverage', 'exitCode': 2, 'measurementComplete': False,
                   'collectors': {'tools': {'interpreters': {}}, 'commands': []}, 'findings': [],
                   'gaps': [{'message': 'the fixture campaign never ran'}], 'notes': []}
        jobs = _jobs(WORKFLOW)
        with tempfile.TemporaryDirectory() as folder:
            adapter = Path(folder) / 'adapter.json'
            adapter.write_text(json.dumps(summary), encoding='utf-8')
            for name in LEGS:
                prints = [step for step in jobs[name]['steps'] if 'report.py' in step.get('run', '')]
                with self.subTest(leg=name):
                    self.assertEqual(1, len(prints))
                    self.assertEqual('true', prints[0].get('continue-on-error'))
                    script = ROOT / re.search(r'(\S+report\.py)', prints[0]['run'])[1]
                    shown = subprocess.run([sys.executable, '-E', '-s', str(script), str(adapter)], cwd=folder,
                                           env=_bare_environment(), capture_output=True, text=True, timeout=60)
                    self.assertNotIn('Traceback', shown.stderr)
                    self.assertIn('the fixture campaign never ran', shown.stdout)


if __name__ == '__main__':
    unittest.main()
