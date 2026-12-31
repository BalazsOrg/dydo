"""The manual Coverage workflow, read as GitHub reads it: a leg's tests decide it, its coverage report never does, and
its evidence reaches its union."""
import json
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from workflow_fixtures import RESULTS, ROOT, WINDOWS_RUNNER, bare_environment, contained, step_environment, within
from workflow_fixtures import checkout as private_checkout
from workflow_fixtures import trx as trx_report
from workflow_reading import command, jobs, runs

WORKFLOW = ROOT / '.github/workflows/coverage.yml'
CI = ROOT / '.github/workflows/ci.yml'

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
# coverage-tools-platforms: Windows runs only the selected .NET tests and the by-name statechart tests; Linux the rest.
SELECTED = {('dotnet', 'windows'), ('statechart', 'windows')}
RUNNER_PLATFORMS = {'ubuntu': 'linux', 'windows': 'windows'}
CANDIDATE = '${{ github.sha }}'
ATTEMPT = '${{ github.run_attempt }}'


def _platforms(job):
    include = (job.get('strategy') or {}).get('matrix', {}).get('include')
    return {entry['platform'] for entry in include} if include else {'linux'}


def _runners(job):
    """Each platform label with the runner image the job actually gets for it."""
    include = (job.get('strategy') or {}).get('matrix', {}).get('include')
    if not include:
        return {'linux': job['runs-on']}
    if job['runs-on'] != '${{ matrix.os }}':
        return {entry['platform']: job['runs-on'] for entry in include}
    return {entry['platform']: entry['os'] for entry in include}


def _always(entity, platforms):
    """It runs on every platform whether an earlier step or needed job succeeded or failed."""
    return all(runs(entity, platform, failed=failed) for platform in platforms for failed in (False, True))


def _indexes(steps, chosen):
    return [index for index, step in enumerate(steps) if chosen(step)]


def _selected(step):
    """A deciding step that runs a selection: the .NET filter or the statechart's by-name Windows runner."""
    return '--filter' in step['run'] or 'statechart_windows_tests.py' in step['run']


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


class CoverageWorkflowTests(unittest.TestCase):

    def test_each_leg_is_decided_by_its_own_tests_on_every_platform(self):
        """Job: contract: coverage-tools-platforms and DR 068 amendments 2026-11-18 (all selected tests pass) and
        2026-12-09 rule 3 (only failed tests turn a job red), each leg runs on the platforms the spec names, and on
        each a runner of that platform runs the job, and exactly one step that runs only its stack's tests decides it
        before its report: the full suite, except the selected .NET tests and the by-name statechart tests on Windows"""
        workflow = jobs(WORKFLOW)
        for name, (stack, platforms) in LEGS.items():
            with self.subTest(leg=name):
                self.assertEqual(platforms, _platforms(workflow[name]))
                self.assertEqual({platform: platform for platform in platforms},
                                 {platform: RUNNER_PLATFORMS.get(image.split('-')[0]) for platform, image
                                  in _runners(workflow[name]).items()})
            steps = workflow[name]['steps']
            for platform in sorted(platforms):
                with self.subTest(leg=name, platform=platform):
                    self.assertTrue(runs(workflow[name], platform))
                    self.assertNotIn('continue-on-error', workflow[name])
                    deciding = [step for step in steps[:_report(steps, stack)]
                                if _tests(step, stack) and runs(step, platform)]
                    self.assertEqual(1, len(deciding), f'{name} on {platform}: {[s.get("name") for s in deciding]}')
                    self.assertNotIn('continue-on-error', deciding[0])
                    self.assertEqual((stack, platform) in SELECTED, _selected(deciding[0]))

    def test_the_coverage_report_never_decides_a_leg(self):
        """Job: contract: DR 068 amendment 2026-12-09 rules 2 and 3, a missing, partial or gapped report is a note:
        the leg's one report step continues on error, and every step after it runs whether a step before it failed or
        not"""
        workflow = jobs(WORKFLOW)
        for name, (stack, platforms) in LEGS.items():
            with self.subTest(leg=name):
                steps = workflow[name]['steps']
                report = _report(steps, stack)
                self.assertEqual('true', steps[report].get('continue-on-error'))
                self.assertEqual([], [step.get('name') for step in steps[report + 1:] if not _always(step, platforms)])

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
                self.assertTrue(_always(uploads[0], platforms))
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
        artifact for the dispatched commit, combines the two platforms' selected reports into the uploaded folder, and
        uploads it; every step runs in an ordinary run"""
        workflow = jobs(WORKFLOW)
        for name, leg in UNIONS.items():
            with self.subTest(union=name):
                job, stack = workflow[name], LEGS[leg][0]
                self.assertEqual(leg, job['needs'])
                self.assertTrue(_always(job, {'linux'}))
                steps = job['steps']
                self.assertEqual([], [step.get('name', step.get('uses')) for step in steps if not runs(step, 'linux')])
                self.assertEqual([CANDIDATE], [step['with']['ref'] for step in steps
                                               if step.get('uses', '').startswith('actions/checkout')])
                self._assert_records_its_legs_result(steps, leg)
                self._assert_selection_feeds_the_upload(steps, leg, stack)

    def _assert_records_its_legs_result(self, steps, leg):
        """The union writes its leg's own result, after a failure too."""
        recorded = [step for step in steps if 'native-job-result.txt' in step.get('run', '')]
        self.assertEqual(1, len(recorded))
        self.assertTrue(runs(recorded[0], 'linux', failed=True))
        self.assertEqual(f'${{{{ needs.{leg}.result }}}}', recorded[0]['env']['PLATFORM_RESULT'])
        self.assertRegex(recorded[0]['run'], r'(?m)^echo "\$PLATFORM_RESULT" > \S+/native-job-result\.txt$')

    def _assert_selection_feeds_the_upload(self, steps, leg, stack):
        """The download feeds the selection, which feeds the combine, whose folder is then uploaded, in that order."""
        downloads = _indexes(steps, lambda step: step.get('uses', '').startswith('actions/download'))
        self.assertEqual(1, len(downloads))
        self.assertEqual(f'{leg}-*-attempt-*', steps[downloads[0]]['with']['pattern'])
        selected = _indexes(steps, lambda step: (command(step.get('run', '')) or '').startswith(
            f'DynaDocs.Tests/coverage/coverage_artifacts.py select --stack {stack} '))
        self.assertEqual(1, len(selected))
        select = steps[selected[0]]['run']
        self.assertIn(f'--expected-commit {CANDIDATE} ', select)
        self.assertEqual(steps[downloads[0]]['with']['path'], re.search(r'--staging (\S+)', select)[1])
        legs = {platform: re.search(rf'--{platform} (\S+)', select)[1] for platform in ('linux', 'windows')}
        shape = rf'DynaDocs\.Tests/coverage/{stack}_platform\.py --linux (\S+) --windows (\S+) --output (\S+)'
        combined = _indexes(steps, lambda step: re.fullmatch(shape, command(step.get('run', '')) or ''))
        self.assertEqual(1, len(combined))
        inputs = re.fullmatch(shape, command(steps[combined[0]]['run']))
        report = f'adapters/{stack}-coverage.json'
        self.assertEqual((f'{legs["linux"]}/{report}', f'{legs["windows"]}/{report}'), inputs.groups()[:2])
        uploads = _indexes(steps, lambda step: step.get('uses', '').startswith('actions/upload-artifact'))
        self.assertEqual(1, len(uploads))
        self.assertTrue(_always(steps[uploads[0]], {'linux'}))
        folder = steps[uploads[0]]['with']['path']
        self.assertTrue(inputs[3] == folder or inputs[3].startswith(folder + '/'), inputs[3])
        order = [downloads[0], selected[0], combined[0], uploads[0]]
        self.assertEqual(sorted(order), order)

    def test_the_windows_dotnet_leg_runs_its_selection_and_requires_each_selected_test_to_pass(self):
        """Job: contract: DR 068 amendment 2026-11-18 and coverage-tools-platforms (a skipped selected test fails the
        Windows run), on Windows the .NET leg runs the preflight's selection filter through the facade into one TRX,
        then a step that does not continue on error passes that TRX only when every selected test ran and passed. The
        preflight, run on a modelled Windows runner, writes that filter: exactly the selected tests"""
        steps = jobs(WORKFLOW)['dotnet-coverage']['steps']
        selected = [index for index, step in enumerate(steps) if _tests(step, 'dotnet') and runs(step, 'windows')
                    and not runs(step, 'linux')]
        self.assertEqual(1, len(selected))
        run = steps[selected[0]]
        self.assertIn('--filter "$WINDOWS_FILTER"', run['run'])
        producer, output = re.fullmatch(r'\$\{\{ steps\.(\w+)\.outputs\.(\w+) \}\}', run['env']['WINDOWS_FILTER']).groups()
        preflight = [step for step in steps[:selected[0]] if step.get('id') == producer and runs(step, 'windows')]
        self.assertEqual(1, len(preflight))
        folder = re.search(r"--results-directory '\$\{\{ github\.workspace \}\}/([^']+)'", run['run'])[1]
        trx = f"{folder}/{re.search(r'LogFileName=([^;\'\"]+\.trx)', run['run'])[1]}"
        self.assertTrue(contained(trx, RESULTS), f'{trx} is outside {RESULTS}')
        checks = [step for step in steps[selected[0] + 1:] if runs(step, 'windows') and not runs(step, 'linux')]
        self.assertEqual(1, len(checks))
        self.assertNotIn('continue-on-error', checks[0])
        selection = json.loads((ROOT / 'DynaDocs.Tests/coverage/dotnet-platforms.json').read_text(encoding='utf-8'))
        declared = selection['windows_tests']['tests']
        sdk = [step['with']['dotnet-version'] for step in steps if step.get('uses', '').startswith('actions/setup-dotnet')]
        with tempfile.TemporaryDirectory() as folder_name:
            checkout = private_checkout(folder_name, selection, tests=True)
            outputs = Path(folder_name) / 'github-output'
            outputs.touch()
            sha = 'c0ffee' * 6 + 'c0ff'
            env = {**bare_environment(), **step_environment(preflight[0], {
                'matrix.platform': 'windows', 'github.sha': sha, 'github.event.pull_request.head.sha': sha}),
                   'GITHUB_OUTPUT': str(outputs)}
            produced = subprocess.run([sys.executable, '-B', '-E', '-s', '-c', WINDOWS_RUNNER, sdk[0], sha],
                                      input=re.search(r"<<'PY'\n(.*)\nPY", preflight[0]['run'], re.S)[1], cwd=checkout,
                                      env=env, capture_output=True, text=True, timeout=120)
            self.assertEqual(0, produced.returncode, produced.stdout + produced.stderr)
            written = dict(line.split('=', 1) for line in outputs.read_text(encoding='utf-8').splitlines() if '=' in line)
        # dotnet test's own filter syntax: any one of the selected fully qualified names.
        self.assertEqual('|'.join(f'FullyQualifiedName={name}' for name in declared), written.get(output))
        script = re.search(r"<<'PY'\n(.*)\nPY", checks[0]['run'], re.S)[1]
        for label, report, passes in (('every selected test passed', trx_report(declared), True),
                                      ('one selected test missing', trx_report(declared[1:]), False),
                                      ('one selected test skipped', trx_report(declared[1:], declared[:1]), False)):
            with self.subTest(label), tempfile.TemporaryDirectory() as folder_name:
                checkout = private_checkout(folder_name, selection)
                self.assertTrue(within(checkout / trx, checkout / RESULTS), f'{trx} resolves outside {RESULTS}')
                (checkout / trx).parent.mkdir(parents=True)
                (checkout / trx).write_text(report, encoding='utf-8')
                checked = subprocess.run([sys.executable, '-B', '-E', '-s', '-'], input=script, cwd=checkout,
                                         env=bare_environment(), capture_output=True, text=True, timeout=120)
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
                                           env=bare_environment(), capture_output=True, text=True, timeout=60)
                    self.assertNotIn('Traceback', shown.stderr)
                    self.assertIn('the fixture campaign never ran', shown.stdout)


if __name__ == '__main__':
    unittest.main()
