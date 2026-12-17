"""The manual Coverage workflow, read as GitHub reads it: a leg's tests decide it, its coverage report never does, and
its evidence reaches its union."""
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from workflow_reading import command, jobs, runs

ROOT = Path(__file__).resolve().parents[3]
WORKFLOW = ROOT / '.github/workflows/coverage.yml'
CI = ROOT / '.github/workflows/ci.yml'
RESULTS = 'DynaDocs.Tests/coverage/results'

# Each native leg, its stack and the platforms the spec runs it on (coverage-tools-platforms: Python and .NET on
# Linux and Windows; statechart's Windows and Linux partitions; the viewer on Linux).
LEGS = {'python-coverage': ('python', {'linux', 'windows'}), 'statechart-coverage': ('statechart', {'linux', 'windows'}),
        'dotnet-coverage': ('dotnet', {'linux', 'windows'}), 'viewer-coverage': ('viewer', {'linux'})}
UNIONS = {'python-coverage-union': 'python-coverage', 'statechart-coverage-union': 'statechart-coverage',
          'dotnet-coverage-union': 'dotnet-coverage'}
# coverage-tools-running: a row's deadline is 1800 s of execution plus 30 s of cleanup; Windows Python coverage
# alone gets 2700 s of execution.
ROW_SECONDS = 1800 + 30
WINDOWS_PYTHON_COVERAGE_SECONDS = 2700 + 30
CANDIDATE = '${{ github.sha }}'
ATTEMPT = '${{ github.run_attempt }}'


def _platforms(job):
    include = (job.get('strategy') or {}).get('matrix', {}).get('include')
    return {entry['platform'] for entry in include} if include else {'linux'}


def _report(steps, stack):
    reports = [index for index, step in enumerate(steps)
               if f'gap_check.py report coverage --stack {stack}' in step.get('run', '')]
    if len(reports) != 1:
        raise AssertionError(f'{stack}: {len(reports)} report coverage steps, expected exactly one')
    return reports[0]


def _tests(step, stack):
    """The step runs the stack's tests and nothing else: the facade's test row, or the selected-by-name Windows
    statechart runner."""
    bare = command(step.get('run', ''))
    return bare is not None and (bare.startswith(f'DynaDocs.Tests/coverage/gap_check.py test --stack {stack}')
                                 or stack == 'statechart'
                                 and bare.startswith('DynaDocs.Tests/coverage/statechart_windows_tests.py '))


def _bare_environment():
    return {'SYSTEMROOT': os.environ['SYSTEMROOT']} if sys.platform == 'win32' else {}


def _trx(passed, skipped=()):
    tests = [*passed, *skipped]
    results = ''.join(f'<UnitTestResult testId="t{index}" testName="{name}" outcome="'
                      f'{"Passed" if name in passed else "NotExecuted"}" />' for index, name in enumerate(tests))
    definitions = ''.join(f'<UnitTest id="t{index}" name="{name}"><TestMethod className="{name.rsplit(".", 1)[0]}" '
                          f'name="{name.rsplit(".", 1)[1]}" /></UnitTest>' for index, name in enumerate(tests))
    return ('<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
            f'<Results>{results}</Results><TestDefinitions>{definitions}</TestDefinitions></TestRun>')


def _shadow(folder):
    """A checkout whose files are links to this repository's, except an empty results folder of its own."""
    shadow = Path(folder) / 'checkout'
    for parent, keep in ((ROOT, 'DynaDocs.Tests'), (ROOT / 'DynaDocs.Tests', 'coverage'),
                         (ROOT / 'DynaDocs.Tests/coverage', 'results')):
        target = shadow / parent.relative_to(ROOT)
        target.mkdir(parents=True, exist_ok=True)
        for entry in parent.iterdir():
            if entry.name not in (keep, '.git') and not (target / entry.name).exists():
                (target / entry.name).symlink_to(entry, target_is_directory=entry.is_dir())
    (shadow / RESULTS).mkdir(exist_ok=True)
    return shadow


class CoverageWorkflowTests(unittest.TestCase):

    def test_each_leg_is_decided_by_its_own_tests_on_every_platform(self):
        """Job: contract: coverage-tools-platforms and DR 068 amendments 2026-11-18 (all selected tests pass) and
        2026-12-09 rule 3 (only failed tests turn a job red), each leg runs on the platforms the spec names, and on
        each a step that runs only its stack's tests, and is not switched off, decides it before its report"""
        workflow = jobs(WORKFLOW)
        for name, (stack, platforms) in LEGS.items():
            with self.subTest(leg=name):
                self.assertEqual(platforms, _platforms(workflow[name]))
            steps = workflow[name]['steps']
            for platform in sorted(platforms):
                with self.subTest(leg=name, platform=platform):
                    deciding = [step for step in steps[:_report(steps, stack)]
                                if _tests(step, stack) and runs(step, platform)]
                    self.assertTrue(deciding, f'no test step decides {name} on {platform}')
                    self.assertEqual([], [step.get('name') for step in deciding if 'continue-on-error' in step])

    def test_the_coverage_report_never_decides_a_leg(self):
        """Job: contract: DR 068 amendment 2026-12-09 rules 2 and 3, a missing, partial or gapped report is a note:
        the leg's one report step continues on error, and every step after it runs after a failure"""
        workflow = jobs(WORKFLOW)
        for name, (stack, platforms) in LEGS.items():
            with self.subTest(leg=name):
                steps = workflow[name]['steps']
                report = _report(steps, stack)
                self.assertEqual('true', steps[report].get('continue-on-error'))
                self.assertEqual([], [step.get('name') for step in steps[report + 1:]
                                      if not all(runs(step, platform, failed=True) for platform in platforms)])

    def test_each_leg_uploads_its_evidence_under_its_attempt(self):
        """Job: contract: coverage-tools-platforms, each matrix leg stamps and uploads the facade's results as
        `<leg>-<platform>-attempt-<run_attempt>` after a failure too, and the viewer leg uploads its results without
        failing for want of files (DR 068 amendment 2026-12-09 rule 3)"""
        workflow = jobs(WORKFLOW)
        for name, (stack, platforms) in LEGS.items():
            with self.subTest(leg=name):
                steps = workflow[name]['steps'][_report(workflow[name]['steps'], stack) + 1:]
                uploads = [step for step in steps if step.get('uses', '').startswith('actions/upload-artifact')]
                self.assertEqual(1, len(uploads))
                self.assertEqual(RESULTS, uploads[0]['with']['path'])
                self.assertTrue(all(runs(uploads[0], platform, failed=True) for platform in platforms))
                if name == 'viewer-coverage':
                    self.assertNotEqual('error', uploads[0]['with'].get('if-no-files-found', 'warn'))
                    continue
                self.assertEqual(f'{name}-${{{{ matrix.platform }}}}-attempt-{ATTEMPT}', uploads[0]['with']['name'])
                stamps = [command(step.get('run', '')) for step in steps[:steps.index(uploads[0])]
                          if 'coverage_artifacts.py stamp' in step.get('run', '')]
                self.assertEqual([f'DynaDocs.Tests/coverage/coverage_artifacts.py stamp --stack {stack} --platform '
                                  f'${{{{ matrix.platform }}}} --run-id ${{{{ github.run_id }}}} --run-attempt {ATTEMPT} '
                                  f'--results {RESULTS}'], stamps)

    def test_a_hung_coverage_report_ends_only_its_own_step(self):
        """Job: contract: coverage-tools-running row deadlines, each report step's own limit outlasts the facade's
        coverage row deadline on every platform the leg runs, and the job's limit outlasts that step plus the test
        row's deadline, so the uploads after it still run"""
        workflow = jobs(WORKFLOW)
        for name, (stack, platforms) in LEGS.items():
            with self.subTest(leg=name):
                job = workflow[name]
                report = job['steps'][_report(job['steps'], stack)]
                deadline = WINDOWS_PYTHON_COVERAGE_SECONDS if stack == 'python' and 'windows' in platforms else ROW_SECONDS
                step_seconds = int(report.get('timeout-minutes', '0')) * 60
                self.assertGreater(step_seconds, deadline)
                self.assertGreater(int(job['timeout-minutes']) * 60, step_seconds + ROW_SECONDS)

    def test_every_union_job_combines_its_legs_reports_for_the_dispatched_candidate(self):
        """Job: contract: coverage-tools-platforms and DR 068 amendment 2026-12-09 rule 3, each union job runs
        whatever its leg concluded, records that leg's own result in native-job-result.txt, selects each leg's
        artifact for the dispatched commit, combines the two platforms' reports and uploads the outcome"""
        workflow = jobs(WORKFLOW)
        for name, leg in UNIONS.items():
            with self.subTest(union=name):
                job, stack = workflow[name], LEGS[leg][0]
                self.assertEqual(leg, job['needs'])
                self.assertTrue(runs(job, 'linux', failed=True))
                steps = job['steps']
                self.assertEqual([CANDIDATE], [step['with']['ref'] for step in steps
                                               if step.get('uses', '').startswith('actions/checkout')])
                self.assertEqual([f'{leg}-*-attempt-*'], [step['with']['pattern'] for step in steps
                                                          if step.get('uses', '').startswith('actions/download')])
                recorded = [step for step in steps if 'native-job-result.txt' in step.get('run', '')]
                self.assertEqual(1, len(recorded))
                self.assertTrue(runs(recorded[0], 'linux', failed=True))
                self.assertEqual(f'${{{{ needs.{leg}.result }}}}', recorded[0]['env']['PLATFORM_RESULT'])
                self.assertRegex(recorded[0]['run'], r'(?m)^echo "\$PLATFORM_RESULT" > \S+/native-job-result\.txt$')
                selected = [index for index, step in enumerate(steps) if (command(step.get('run', '')) or '').startswith(
                    f'DynaDocs.Tests/coverage/coverage_artifacts.py select --stack {stack} ')]
                self.assertEqual(1, len(selected))
                self.assertIn(f'--expected-commit {CANDIDATE} ', steps[selected[0]]['run'])
                combined = [step for step in steps[selected[0] + 1:] if re.fullmatch(
                    rf'DynaDocs\.Tests/coverage/{stack}_platform\.py --linux \S+ --windows \S+ --output \S+',
                    command(step.get('run', '')) or '')]
                self.assertEqual(1, len(combined))
                uploads = [step for step in steps if step.get('uses', '').startswith('actions/upload-artifact')]
                self.assertTrue(uploads and all(runs(step, 'linux', failed=True) for step in uploads))

    def test_the_windows_dotnet_leg_runs_its_selection_and_requires_each_selected_test_to_pass(self):
        """Job: contract: DR 068 amendment 2026-11-18 and coverage-tools-platforms (a skipped selected test fails the
        Windows run), on Windows the .NET leg runs the preflight's selection filter through the facade into one TRX,
        then a step that does not continue on error passes that TRX only when every selected test ran and passed"""
        steps = jobs(WORKFLOW)['dotnet-coverage']['steps']
        preflight = [step for step in steps if step.get('id') == 'preflight']
        self.assertEqual(1, len(preflight))
        self.assertIn('windows_filter(', preflight[0]['run'])
        self.assertIn('GITHUB_OUTPUT', preflight[0]['run'])
        selected = [index for index, step in enumerate(steps) if _tests(step, 'dotnet') and runs(step, 'windows')
                    and not runs(step, 'linux')]
        self.assertEqual(1, len(selected))
        run = steps[selected[0]]
        self.assertEqual('${{ steps.preflight.outputs.filter }}', run['env']['WINDOWS_FILTER'])
        self.assertIn('--filter "$WINDOWS_FILTER"', run['run'])
        folder = re.search(r"--results-directory '\$\{\{ github\.workspace \}\}/([^']+)'", run['run'])[1]
        trx = f"{folder}/{re.search(r'LogFileName=([^;\'\"]+\.trx)', run['run'])[1]}"
        checks = [step for step in steps[selected[0] + 1:] if runs(step, 'windows') and not runs(step, 'linux')]
        self.assertEqual(1, len(checks))
        self.assertNotIn('continue-on-error', checks[0])
        if sys.platform == 'win32':
            self.skipTest('the check runs in a linked copy of this checkout, and Windows links need a privilege')
        selection = json.loads((ROOT / 'DynaDocs.Tests/coverage/dotnet-platforms.json').read_text(encoding='utf-8'))
        declared = selection['windows_tests']['tests']
        script = re.search(r"<<'PY'\n(.*)\nPY", checks[0]['run'], re.S)[1]
        for label, report, passes in (('every selected test passed', _trx(declared), True),
                                      ('one selected test missing', _trx(declared[1:]), False),
                                      ('one selected test skipped', _trx(declared[1:], declared[:1]), False)):
            with self.subTest(label), tempfile.TemporaryDirectory() as folder_name:
                checkout = _shadow(folder_name)
                (checkout / trx).parent.mkdir(parents=True)
                (checkout / trx).write_text(report, encoding='utf-8')
                checked = subprocess.run([sys.executable, '-E', '-s', '-'], input=script, cwd=checkout,
                                         env=_bare_environment(), capture_output=True, text=True, timeout=120)
                self.assertEqual(passes, checked.returncode == 0, checked.stdout + checked.stderr)

    def test_the_windows_statechart_leg_runs_cis_selected_by_name_check(self):
        """Job: contract: coverage-tools-running, the statechart coverage leg runs the same selected-by-name Windows
        check as CI's statechart-tests job, under the same condition"""
        def check(path, job):
            steps = [step for step in jobs(path)[job]['steps'] if 'statechart_windows_tests.py' in step.get('run', '')]
            self.assertEqual(1, len(steps), f'{path.name} {job}')
            return steps[0]['if'], steps[0]['run']

        self.assertEqual(check(CI, 'statechart-tests'), check(WORKFLOW, 'statechart-coverage'))

    def test_each_print_step_shows_its_own_report_even_when_it_measured_nothing(self):
        """Job: contract: DR 068 amendment 2026-12-09 rule 2, a run that produced no report is exit 2 with its gap:
        each leg's print step reads its own stack's report, renders that gap, and continues on error whatever exit the
        summary carries"""
        summary = {'stack': 'python', 'gate': 'coverage', 'exitCode': 2, 'measurementComplete': False,
                   'collectors': {'tools': {'interpreters': {}}, 'commands': []}, 'findings': [],
                   'gaps': [{'message': 'the fixture campaign never ran'}], 'notes': []}
        workflow = jobs(WORKFLOW)
        with tempfile.TemporaryDirectory() as folder:
            adapter = Path(folder) / 'adapter.json'
            adapter.write_text(json.dumps(summary), encoding='utf-8')
            for name, (stack, _) in LEGS.items():
                prints = [step for step in workflow[name]['steps'] if 'report.py' in step.get('run', '')]
                with self.subTest(leg=name):
                    self.assertEqual(1, len(prints))
                    self.assertEqual('true', prints[0].get('continue-on-error'))
                    self.assertEqual(f'DynaDocs.Tests/coverage/report.py {RESULTS}/adapters/{stack}-coverage.json',
                                     command(prints[0]['run']))
                    script = ROOT / 'DynaDocs.Tests/coverage/report.py'
                    shown = subprocess.run([sys.executable, '-E', '-s', str(script), str(adapter)], cwd=folder,
                                           env=_bare_environment(), capture_output=True, text=True, timeout=60)
                    self.assertNotIn('Traceback', shown.stderr)
                    self.assertIn('the fixture campaign never ran', shown.stdout)


if __name__ == '__main__':
    unittest.main()
