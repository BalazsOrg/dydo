"""Coverage is a metric, not a gate (DR 068 G1, DYD-2355).

`report coverage` measures it and `gate coverage` stays its alias through 4.0.0. A coverage row exits 1
only when its own tests fail and 2 only when it produces no report: unreached code, unmeasurable
files, sources absent from the campaign, modules without points and the static row's cognitive and
parameter limits all land in the report with exit 0. A platform union refuses only reports of
different commits; failed tests and a missing, partial or gapped platform report are notes. In the
manual Coverage workflow each leg's plain test step decides its job, never its coverage report."""
import contextlib
import io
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
RUNNERS = (TOOLS / 'gap_check.py', ROOT / 'dydo/reference/gap-check.example.py')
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


class ReportCoverageVerbTests(unittest.TestCase):
    def test_report_coverage_selects_the_coverage_rows(self):
        """Job: contract: DR 068 G1, DYD-2355, `report coverage` runs the coverage capability of the
        selected stacks, and `report` names nothing else"""
        for runner in RUNNERS:
            with self.subTest(runner=runner.name):
                facade = runpy.run_path(str(runner))
                self.assertEqual(('report coverage', ('coverage',), None, ['python', 'node'], []),
                                 facade['request'](['report', 'coverage', '--stack', 'python,node']))
                self.assertEqual(('report coverage', ('coverage',), None, None, []),
                                 facade['request'](['report', 'coverage']))
                for wrong in (['report'], ['report', 'static'], ['report', 'mutation', '--since', 'B']):
                    with self.assertRaises(facade['ContractError']):
                        facade['request'](wrong)

    def test_help_names_report_coverage_and_the_deprecated_alias(self):
        """Job: contract: DR 068 G1, DYD-2355, the facade's help names `report coverage` and calls
        `gate coverage` its deprecated alias"""
        for runner in RUNNERS:
            with self.subTest(runner=runner.name):
                text = runpy.run_path(str(runner))['HELP']
                self.assertIn('report coverage [--stack NAME[,NAME]]', text)
                self.assertRegex(text, r'gate coverage .*deprecated alias of report coverage')
                self.assertNotIn('gate static|coverage', text)

    def test_gate_coverage_is_an_alias_with_the_same_rows_and_result(self):
        """Job: contract: DR 068 G1, DYD-2355, `gate coverage` keeps working through 4.0.0 as the same
        operation, so it records the same rows and result artifact, and says it is deprecated"""
        for runner in RUNNERS:
            with self.subTest(runner=runner.name):
                facade = runpy.run_path(str(runner))
                stderr = io.StringIO()
                with contextlib.redirect_stderr(stderr):
                    alias = facade['request'](['gate', 'coverage', '--stack', 'dotnet'])
                self.assertEqual(facade['request'](['report', 'coverage', '--stack', 'dotnet']), alias)
                self.assertIn('deprecated alias of report coverage', stderr.getvalue())
                self.assertEqual(('gate static', ('static',), None, None, []),
                                 facade['request'](['gate', 'static']))
                self.assertEqual(('gate mutation', ('mutation',), 'BASE', None, []),
                                 facade['request'](['gate', 'mutation', '--since', 'BASE']))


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

    def test_sources_absent_from_the_campaign_are_notes_and_exit_0(self):
        """Job: contract: DR 068 G1, DYD-2355, inventory sources the native .NET campaign did not
        measure land in the report and exit 0"""
        import gate_adapter
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([{'path': 'src/A.cs', 'language': 'cs', 'role': 'target'}],
                                [{'path': 'P.csproj', 'compile': ['src/A.cs'], 'testProject': False,
                                  'assembly': 'bin/P.dll'}])

            def campaign(_argv, _cwd):
                (run.raw / 'raw').mkdir(parents=True)
                (run.raw / 'raw' / 'subject.json').write_text('{"exit": 0}', encoding='utf-8')
                joined = {'schema': 1, 'modules': [],
                          'targets': [{'project': 'P.csproj', 'assembly': 'P', 'modules': []}]}
                (run.raw / 'raw' / 'joined.json').write_text(json.dumps(joined), encoding='utf-8')
                return 0

            with (mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=campaign),
                  mock.patch('dotnet_platform.native_platform', return_value='linux'),
                  mock.patch('dotnet_platform.load_selection', return_value={})):
                report = gate_adapter.collect_dotnet_coverage(ROOT, run.raw, run.inventory)
            exit_code, payload = run.publish('dotnet', report)
        self.assertEqual(0, exit_code)
        self.assertEqual([['src/A.cs']], [note['sources'] for note in payload['notes']])


_JS_JOIN_DRIVER = """const { join } = require(process.argv[2]);
const metrics = { moduleMetrics: () => ({}), analyze: () => ({ methods: [
  { id: 'f', start: 0, end: 15, line: 1, column: 0, end_line: 1, end_column: 15 }] }) };
process.stdout.write(JSON.stringify(join(process.argv[3], process.argv[4], JSON.parse(process.argv[5]), metrics)));
"""


class JoinAbsenceTests(unittest.TestCase):
    """A target or callable the tool left out of its output is a note; integrity faults still raise."""

    def test_a_typescript_module_or_callable_absent_from_lcov_is_a_note_and_exits_0(self):
        """Job: contract: DR 068 G1, DYD-2355, an executable viewer module with no LCOV record and a
        callable with no LCOV point land in the report as notes, and the row exits 0"""
        import gate_adapter
        walked = {'viewer/src/a.ts': {'runtime': True, 'methods': [], 'module': {'cc': 1, 'cognitive': 0}},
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
        with tempfile.TemporaryDirectory() as folder:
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
                                    capture_output=True, text=True)
        self.assertEqual(0, joined.returncode, joined.stderr)
        notes = coverage_notes(json.loads(joined.stdout)['modules'])
        self.assertEqual([('lib/a.js', 'no-points', 'f'), ('lib/b.js', 'absent-from-campaign', None)],
                         [(note['path'], note['kind'], note['member']) for note in notes])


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
                                     str(output), json.dumps(['lib/a.js'])], capture_output=True, text=True)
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


def _statechart_campaign(run, platform):
    return {'runner': 'node --test', 'stack': 'statechart', 'base': ROOT, 'lcov': run.raw / 'lcov.info',
            'failing': [], 'platform': platform, 'selection': _STATECHART_SELECTION,
            'facts': {'child_exit': 0, 'suite_exit': 0}, 'commands': [], 'artifacts': []}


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

    def test_a_skipped_selected_windows_dotnet_test_fails_the_row(self):
        """Job: contract: DR 068 G1, DR 068 amendment 2026-11-18, DYD-2355, a selected Windows .NET
        test that was skipped fails the row with exit 1"""
        import gate_adapter
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([])

            def campaign(_argv, _cwd):
                (run.raw / 'raw').mkdir(parents=True)
                (run.raw / 'raw' / 'subject.json').write_text('{"exit": 0}', encoding='utf-8')
                (run.raw / 'raw' / 'altcover-runner.stdout').write_text(
                    'Passed! - Failed: 0, Passed: 1, Skipped: 1, Total: 2\n', encoding='utf-8')
                return 0

            with (mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=campaign),
                  mock.patch('dotnet_platform.native_platform', return_value='windows'),
                  mock.patch('dotnet_platform.load_selection', return_value={}),
                  mock.patch('dotnet_platform.discover_windows_tests', return_value={})):
                report = gate_adapter.collect_dotnet_coverage(ROOT, run.raw, run.inventory)
            exit_code, payload = run.publish('dotnet', report)
        self.assertEqual(1, exit_code)
        self.assertEqual(['functional'], [item['gate'] for item in payload['findings']])
        self.assertIn('skipped 1', payload['findings'][0]['failingTestsSummary'])

    def test_a_skipped_selected_windows_statechart_test_fails_the_row(self):
        """Job: contract: DR 068 G1, DR 068 amendment 2026-11-18, DYD-2355, a selected Windows
        statechart test that was skipped fails the row with exit 1"""
        import gate_adapter
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([])
            run.raw.mkdir()
            (run.raw / 'suite.tap').write_text('ok 1 - a\nok 2 - b # SKIP\n', encoding='utf-8')
            with (mock.patch.object(gate_adapter, '_walked_targets', return_value=({}, [], [])),
                  mock.patch('statechart_platform.measured_modules', return_value=[])):
                report = gate_adapter._typescript_coverage(ROOT, run.raw, run.inventory,
                                                           _statechart_campaign(run, 'windows'))
            exit_code, payload = run.publish('statechart', report)
        self.assertEqual(1, exit_code)
        self.assertEqual([['b']], [item['failingTests'] for item in payload['findings']])

    def test_a_complete_dotnet_campaign_with_failed_tests_and_unconfirmed_cleanup_exits_1(self):
        """Job: contract: DR 068 G1, DYD-2355, a campaign that completed with failed tests keeps that
        verdict when its runner exits 2 for unconfirmed cleanup"""
        import gate_adapter
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            run.write_inventory([])

            def campaign(_argv, _cwd):
                (run.raw / 'raw').mkdir(parents=True)
                (run.raw / 'raw' / 'subject.json').write_text('{"exit": 1}', encoding='utf-8')
                (run.raw / 'identities.json').write_text(json.dumps({'campaign': {
                    'complete': True, 'cleanup_confirmed': True, 'subject_status': 1}}), encoding='utf-8')
                return 2

            with (mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=campaign),
                  mock.patch('dotnet_platform.native_platform', return_value='linux'),
                  mock.patch('dotnet_platform.load_selection', return_value={})):
                report = gate_adapter.collect_dotnet_coverage(ROOT, run.raw, run.inventory)
            exit_code, payload = run.publish('dotnet', report)
        self.assertEqual(1, exit_code)
        self.assertEqual([('functional', 1)], [(item['gate'], item['child_exit']) for item in payload['findings']])

    def test_the_derived_test_row_fails_on_a_recorded_failure_despite_exit_0(self):
        """Job: contract: DR 068 G1, DYD-2355, under --force-run a coverage row recording a failed
        selected test fails the derived test row even though its run exited 0"""
        stack = {'name': 'dotnet', 'cwd': '.', 'capabilities': {'coverage': {'suiteVerdict': {
            'exit': ['collectors', 'c', 'facts', 'child_exit'],
            'failure': ['collectors', 'c', 'findings', {'gate': 'functional'}]}}}}
        summary = {'collectors': {'c': {'facts': {'child_exit': 0}, 'findings': [
            {'gate': 'functional', 'child_exit': 0, 'failingTests': ['b'], 'failingTestsSummary': '1 skipped'}]}}}
        for runner in RUNNERS:
            with self.subTest(runner=runner.name), tempfile.TemporaryDirectory() as folder:
                root = Path(folder)
                (root / 's.json').write_text(json.dumps(summary), encoding='utf-8')
                row = {'state': 'failed', 'artifacts': [{'path': 's.json', 'required': True}]}
                verdict = runpy.run_path(str(runner))['suite_verdict'](root, stack, row)
                self.assertEqual('failed', verdict['state'])

    def test_the_derived_test_row_fails_closed_without_a_findings_list(self):
        """Job: contract: DR 068 G1, DYD-2355, under --force-run a passing exit beside a missing, null
        or malformed findings field establishes no suite verdict: the derived test row is invalid"""
        stack = {'name': 'dotnet', 'cwd': '.', 'capabilities': {'coverage': {'suiteVerdict': {
            'exit': ['collectors', 'c', 'facts', 'child_exit'],
            'failure': ['collectors', 'c', 'findings', {'gate': 'functional'}]}}}}
        cases = {'missing': {}, 'null': {'findings': None}, 'not a list': {'findings': 'x'},
                 'not finding objects': {'findings': [1]}}
        for runner in RUNNERS:
            for name, findings in cases.items():
                with self.subTest(runner=runner.name, findings=name), tempfile.TemporaryDirectory() as folder:
                    root = Path(folder)
                    summary = {'collectors': {'c': {'facts': {'child_exit': 0}, **findings}}}
                    (root / 's.json').write_text(json.dumps(summary), encoding='utf-8')
                    row = {'state': 'passed', 'artifacts': [{'path': 's.json', 'required': True}]}
                    verdict = runpy.run_path(str(runner))['suite_verdict'](root, stack, row)
                    self.assertEqual('invalid', verdict['state'])
                    self.assertIn('does not record a findings list', verdict['reason'])

    def test_a_statechart_module_the_platform_scope_drops_is_still_noted(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2366, a statechart module with a callable and no
        measured line is noted before the platform scope drops it"""
        import gate_adapter
        callable_row = {'kind': 'callable', 'line': 1, 'end_line': 2, 'cc': 1, 'cognitive': 1, 'parameters': 0,
                        'constructor': False}
        measured = [{'path': 's/a.ts', 'language': 'typescript', 'executable': True, 'lines': {'1': 1}, 'branches': {},
                     'methods': [{**callable_row, 'id': 'a::f', 'body_lines': {'1': 1}, 'covered': 1, 'total': 1}]},
                    {'path': 's/b.ts', 'language': 'typescript', 'executable': False, 'lines': {}, 'branches': {},
                     'methods': [{**callable_row, 'id': 'b::g', 'body_lines': {}, 'covered': 0, 'total': 0}]}]
        with tempfile.TemporaryDirectory() as folder:
            run = _Run(folder)
            root = Path(folder).resolve() / 'repo'
            (root / 's').mkdir(parents=True)
            for module in measured:
                (root / module['path']).write_text('export function f() {}\n', encoding='utf-8')
            run.write_inventory([])
            run.raw.mkdir()
            with (mock.patch.object(gate_adapter, '_walked_targets', return_value=({}, [], [])),
                  mock.patch('statechart_platform.measured_modules', return_value=measured)):
                report = gate_adapter._typescript_coverage(root, run.raw, run.inventory,
                                                           _statechart_campaign(run, 'linux'))
            exit_code, payload = run.publish('statechart', report)
        self.assertEqual(0, exit_code)
        self.assertEqual(['s/a.ts'], [module['path'] for module in payload['collectors']['typescript-coverage']['facts']['modules']])
        self.assertEqual([('s/b.ts', 'no-points')], [(note['path'], note['kind']) for note in payload['notes']])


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
            'dotnet': [mock.patch('dotnet_platform.native_platform', return_value='linux'),
                       mock.patch('dotnet_platform.load_selection', return_value={}),
                       mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=self.runner_passed)],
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
            'dotnet': [mock.patch('dotnet_platform.native_platform', return_value='linux'),
                       mock.patch('dotnet_platform.load_selection', return_value={}),
                       mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=self.runner_failed)],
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
    def runner_failed(argv, _cwd):
        evidence = _argument(argv, '--assurance-output') / 'raw'
        evidence.mkdir(parents=True)
        # The suite failed; its command log names no streams, so reading that log raises.
        (evidence / 'subject.json').write_text('{"exit": 1}', encoding='utf-8')
        (evidence / 'commands.json').write_text('[{"name": "altcover-runner", "exit": 1}]', encoding='utf-8')
        return 1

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
    def runner_passed(argv, _cwd):
        evidence = _argument(argv, '--assurance-output') / 'raw'
        evidence.mkdir(parents=True)
        (evidence / 'subject.json').write_text('{"exit": 0}', encoding='utf-8')
        (evidence / 'commands.json').write_text('[{"name": "altcover-runner", "exit": 0}]', encoding='utf-8')
        return 2  # the campaign's join raised after its runner passed; the row has no streams to hash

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
        for stack in ('python', 'node', 'dotnet', 'viewer', 'statechart'):
            with self.subTest(stack=stack), tempfile.TemporaryDirectory() as folder:
                exit_code, payload = self.crash_after_passing_suite(stack, folder)
                self.assertEqual(2, exit_code)
                self.assertEqual([], payload['findings'])
                self.assertTrue(payload['gaps'])

    def test_a_crash_after_a_failed_suite_still_exits_1(self):
        """Job: contract: DR 068 G1, DYD-2355, for every stack a step that raises after the suite failed
        keeps the failed tests: exit 1 with the functional finding beside the error"""
        for stack in ('python', 'node', 'dotnet', 'viewer', 'statechart'):
            with self.subTest(stack=stack), tempfile.TemporaryDirectory() as folder:
                exit_code, payload = self.crash_after_failed_suite(stack, folder)
                self.assertEqual(1, exit_code, payload)
                self.assertEqual(['functional'], [finding['gate'] for finding in payload['findings']])
                self.assertTrue(payload['gaps'])

    @staticmethod
    def c8_campaign(suite, targets=('lib/a.js',)):
        """javascript_coverage.cjs over one target, its test command `node suite.js OUTPUT` running `suite`."""
        with tempfile.TemporaryDirectory() as folder:
            root, output = Path(folder).resolve() / 'repo', Path(folder).resolve() / 'out'
            (root / 'lib').mkdir(parents=True)
            (root / 'lib' / 'a.js').write_text('module.exports = 1;\n', encoding='utf-8')
            (root / 'suite.js').write_text(suite, encoding='utf-8')
            return subprocess.run(['node', str(TOOLS / 'javascript_coverage.cjs'), '--root', str(root),
                                   '--output', str(output), '--targets-json', json.dumps(list(targets)),
                                   '--command-json', json.dumps(['{node}', 'suite.js', str(output)])],
                                  capture_output=True, text=True)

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
                                      '-p', 'test_*.py'], cwd=TOOLS, capture_output=True, text=True)
                self.assertEqual(expected, run.returncode, run.stderr)
                self.assertEqual({'exit': expected}, json.loads(verdict.read_text(encoding='utf-8')))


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

    @staticmethod
    def dotnet_row(folder, child, subject=None):
        """The dotnet row when its campaign exits `child` and its suite recorded exit `subject`
        (None: no record)."""
        import gate_adapter
        run = _Run(folder)
        run.write_inventory([])

        def campaign(_argv, _cwd):
            evidence = run.raw / 'raw'
            evidence.mkdir(parents=True)
            if subject is not None:
                (evidence / 'subject.json').write_text(json.dumps({'exit': subject}), encoding='utf-8')
            return child

        with (mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=campaign),
              mock.patch('dotnet_platform.native_platform', return_value='linux'),
              mock.patch('dotnet_platform.load_selection', return_value={})):
            report = gate_adapter.collect_dotnet_coverage(ROOT, run.raw, run.inventory)
        return run.publish('dotnet', report)

    def test_a_dotnet_runner_failure_is_a_test_failure_only_when_the_suite_recorded_one(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2495, the AltCover runner's exit also covers its
        collection: a failed runner after the suite recorded a pass, or with no record of the suite,
        is no report, exit 2; a suite that recorded failed tests is exit 1"""
        cases = {'collection failed after passing tests': (1, 0, 2), 'runner failed, no suite record': (1, None, 2),
                 'campaign incomplete, no suite record': (2, None, 2), 'suite recorded failed tests': (1, 1, 1)}
        for name, (child, subject, expected) in cases.items():
            with self.subTest(name), tempfile.TemporaryDirectory() as folder:
                exit_code, payload = self.dotnet_row(folder, child, subject)
                self.assertEqual(expected, exit_code, payload)
                self.assertEqual(['functional'] if expected == 1 else [],
                                 [finding['gate'] for finding in payload['findings']])

    def test_the_dotnet_campaign_takes_its_test_verdict_from_the_suite_record(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2495, the campaign returns 1 only when its suite
        recorded failed tests, and raises, exit 2, when the runner failed after a passing record or
        the suite recorded nothing"""
        import csharp_coverage
        cases = {'collection failed after passing tests': (0, 'after the tests passed'),
                 'no suite record': (None, 'recorded no verdict'), 'failed tests': (1, 1)}
        for name, (subject, expected) in cases.items():
            with self.subTest(name), tempfile.TemporaryDirectory() as folder:
                result_root = Path(folder) / 'results'

                def runner(_name, _command, _root, output, _commands, subject=subject):
                    if subject is not None:
                        (output / 'subject.json').write_text(json.dumps({'exit': subject}), encoding='utf-8')
                    return {'exit': 1}

                with (mock.patch.dict('os.environ'),
                      mock.patch.object(csharp_coverage, '_build', return_value={}),
                      mock.patch.object(csharp_coverage, '_instrument', return_value=True),
                      mock.patch.object(csharp_coverage, '_run_recorded', side_effect=runner)):
                    if isinstance(expected, int):
                        self.assertEqual(expected, csharp_coverage.run_campaign(folder, result_root))
                    else:
                        with self.assertRaisesRegex(ValueError, expected):
                            csharp_coverage.run_campaign(folder, result_root)

    def test_the_dotnet_subject_records_its_own_verdict(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2495, the measured suite records its own exit, the
        verdict AltCover's collection around it cannot change"""
        import csharp_coverage
        for status in (0, 1):
            with self.subTest(status=status), tempfile.TemporaryDirectory() as folder:
                completed = subprocess.CompletedProcess([], status)
                with mock.patch.object(csharp_coverage.subprocess, 'run', return_value=completed):
                    self.assertEqual(status, csharp_coverage.run_subject(ROOT, Path(folder) / 'subject.json'))
                self.assertEqual(status, csharp_coverage.recorded_suite(folder))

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
                                     cwd=TOOLS, capture_output=True, text=True)
                self.assertEqual(expected, run.returncode, run.stderr)
        import python_suite
        self.assertEqual(UNRECORDED_FAILURE, getattr(python_suite, 'UNRECORDED_FAILURE', None))

    def test_python_and_dotnet_report_a_failure_carried_on_the_exit_as_failed_tests(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2498, a Python or .NET suite that failed and exited
        UNRECORDED_FAILURE without a readable record exits 1 with the functional finding, never 2"""
        import gate_adapter

        def dotnet(argv, _cwd):
            (_argument(argv, '--assurance-output') / 'raw').mkdir(parents=True)
            return UNRECORDED_FAILURE

        patches = {
            'python': [mock.patch('python_platform.load_selection', return_value={}),
                       mock.patch('python_coverage._run_reported', side_effect=_reported(None, UNRECORDED_FAILURE))],
            'dotnet': [mock.patch('dotnet_platform.native_platform', return_value='linux'),
                       mock.patch('dotnet_platform.load_selection', return_value={}),
                       mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=dotnet)]}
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

    def test_the_dotnet_campaign_carries_a_failure_its_subject_cannot_record(self):
        """Job: contract: DR 068 G1, DYD-2355, DYD-2498, a .NET subject whose tests failed and whose verdict
        cannot be written exits UNRECORDED_FAILURE, and the campaign passes that exit up"""
        import csharp_coverage
        with tempfile.TemporaryDirectory() as folder:
            with mock.patch.object(csharp_coverage.subprocess, 'run', return_value=subprocess.CompletedProcess([], 1)):
                self.assertEqual(UNRECORDED_FAILURE,
                                 csharp_coverage.run_subject(ROOT, Path(folder) / 'missing' / 'subject.json'))
            with (mock.patch.dict('os.environ'),
                  mock.patch.object(csharp_coverage, '_build', return_value={}),
                  mock.patch.object(csharp_coverage, '_instrument', return_value=True),
                  mock.patch.object(csharp_coverage, '_run_recorded', return_value={'exit': UNRECORDED_FAILURE})):
                self.assertEqual(UNRECORDED_FAILURE, csharp_coverage.run_campaign(folder, Path(folder) / 'results'))

    def test_a_campaign_without_a_report_does_not_say_its_tests_failed(self):
        """Job: contract: DYD-2355, DYD-2499, run_tests.py names a campaign's exit 2 as a measurement or
        collection failure, not failed tests"""
        import run_tests
        output = io.StringIO()
        with (mock.patch.object(sys, 'argv', ['run_tests.py', '--assurance-output', '/unused']),
              mock.patch.object(run_tests, 'contain_descendants', return_value=None),
              mock.patch.object(run_tests, 'run_tests', return_value=2),
              contextlib.redirect_stdout(output), self.assertRaises(SystemExit) as exited):
            run_tests.main()
        self.assertEqual(2, exited.exception.code)
        self.assertIn('measurement or collection failed', output.getvalue())
        self.assertNotIn('Tests failed', output.getvalue())


def _platform_report(commit, findings=(), notes=()):
    """A platform report whose measurement the union cannot use: no platform receipt."""
    return {'schema': 1, 'stack': 'python', 'gate': 'coverage', 'candidate': {'commit': commit, 'dirty': False},
            'collectors': {'python-coverage': {'facts': {}}}, 'findings': list(findings), 'gaps': [],
            'notes': list(notes), 'measurementComplete': not notes, 'exitCode': 1 if findings else 0}


def _git(repo, *args):
    return subprocess.run(['git', '-c', 'user.name=t', '-c', 'user.email=t@example.invalid',
                           '-c', 'commit.gpgsign=false', '-c', 'core.hooksPath=', *args],
                          cwd=repo, check=True, capture_output=True, text=True).stdout.strip()


class PlatformUnionTests(unittest.TestCase):
    def setUp(self):
        """A clean pinned checkout: the commit every same-candidate report below measured."""
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.folder = Path(folder.name).resolve()
        self.repo = self.folder / 'checkout'
        self.repo.mkdir()
        _git(self.repo, 'init', '-q')
        _git(self.repo, 'commit', '-q', '--allow-empty', '-m', 'candidate')
        self.commit = _git(self.repo, 'rev-parse', 'HEAD')

    def union(self, linux, windows):
        """python_platform.py's exit and union output for these platform reports; None means absent."""
        import python_platform
        paths = {}
        for platform, report in (('linux', linux), ('windows', windows)):
            paths[platform] = self.folder / f'{platform}.json'
            if report is not None:
                paths[platform].write_text(json.dumps(report), encoding='utf-8')
        output = self.folder / 'union.json'
        argv = ['python_platform.py', '--linux', str(paths['linux']), '--windows', str(paths['windows']),
                '--output', str(output), '--root', str(self.repo)]
        with (mock.patch.object(sys, 'argv', argv), contextlib.redirect_stdout(io.StringIO()),
              contextlib.redirect_stderr(io.StringIO())):
            code = python_platform.main()
        return code, json.loads(output.read_text(encoding='utf-8')) if output.is_file() else None

    def test_a_union_with_a_gap_passes_with_notes(self):
        """Job: contract: DR 068 G1, DYD-2355, a missing platform report and a gapped one are notes in
        the union output, not a failure"""
        gapped = _platform_report(self.commit, notes=[{'kind': 'unmeasurable', 'message': 'bin/tool'}])
        code, union = self.union(gapped, None)
        self.assertEqual(0, code)
        self.assertEqual(self.commit, union['commit'])
        self.assertEqual([('linux', 'bin/tool'), ('windows', 'no platform report')],
                         [(note['platform'], note['message']) for note in union['notes']
                          if not note['message'].startswith('unusable')])

    def test_malformed_fields_of_a_same_commit_report_are_notes(self):
        """Job: contract: DR 068 G1, DYD-2355, a same-commit report whose gaps, findings or notes are
        malformed is noted in the union output, not a crash"""
        partial = {**_platform_report(self.commit), 'gaps': None, 'findings': None, 'notes': 'x', 'exitCode': 2}
        code, union = self.union(partial, _platform_report(self.commit))
        self.assertEqual(0, code)
        messages = [note['message'] for note in union['notes'] if note['platform'] == 'linux']
        for key in ('findings', 'gaps', 'notes'):
            self.assertIn(f"the report's {key} field is not a list", messages)
        self.assertIn('the platform run produced no complete report', messages)

    def test_a_union_across_different_commits_still_refuses(self):
        """Job: contract: DR 068 G1, DYD-2355, reports of different commits never combine"""
        code, union = self.union(_platform_report(self.commit), _platform_report('decade'))
        self.assertEqual(2, code)
        self.assertIsNone(union)

    def test_a_union_notes_a_platform_s_failed_tests_and_leaves_the_verdict_to_the_leg(self):
        """Job: contract: DR 068 G1, DYD-2355, a union refuses only on commit identity: failed tests a
        same-commit report records are a note, because each leg's own test step decides its job"""
        failed = _platform_report(self.commit, findings=[{'gate': 'functional', 'child_exit': 1}])
        code, union = self.union(failed, _platform_report(self.commit))
        self.assertEqual(0, code)
        self.assertIn(('linux', "the instrumented run recorded failed tests; the leg's test step decides"),
                      [(note['platform'], note['message']) for note in union['notes']])

    def test_the_other_unions_note_a_missing_platform_report(self):
        """Job: contract: DR 068 G1, DYD-2355, the .NET and statechart unions note a missing platform
        report the same way and exit 0"""
        import coverage_union
        import dotnet_platform
        import statechart_platform
        for module, stack in ((dotnet_platform, 'dotnet'), (statechart_platform, 'statechart')):
            with self.subTest(stack=stack):
                linux, output = self.folder / f'{stack}-linux.json', self.folder / f'{stack}-union.json'
                linux.write_text(json.dumps({**_platform_report(self.commit), 'stack': stack}), encoding='utf-8')
                denominator = [self.folder / 'denominator'] if stack == 'dotnet' else []
                with contextlib.redirect_stdout(io.StringIO()):
                    code = coverage_union.run(lambda left, right, notes, module=module, denominator=denominator:
                                              module.verify_union(left, right, self.repo, *denominator, notes),
                                              linux, self.folder / 'absent.json', output)
                self.assertEqual(0, code)
                union = json.loads(output.read_text(encoding='utf-8'))
                self.assertEqual(['linux', 'windows'], [note['platform'] for note in union['notes']])


class LegSelectionTests(unittest.TestCase):
    def test_a_failed_or_missing_leg_is_a_receipt_note(self):
        """Job: contract: DR 068 G1, DYD-2355, the union job takes a failed leg's artifact and notes a
        leg that left none, instead of refusing to combine"""
        from coverage_artifacts import identity, leg_attempts, select
        jobs = [{'name': 'python-coverage (ubuntu-24.04, linux)', 'conclusion': 'failure',
                 'started_at': '2026-12-09T10:00:00+00:00'},
                {'name': 'python-coverage (windows-latest, windows)', 'conclusion': 'cancelled',
                 'started_at': '2026-12-09T10:00:00+00:00'}]
        attempts = [{'run_attempt': 1, 'run_started_at': '2026-12-09T09:59:00+00:00'}]
        executions = leg_attempts(jobs, attempts, 'python', 1)
        self.assertEqual({'linux': 1, 'windows': 1}, executions)
        with tempfile.TemporaryDirectory() as folder:
            staging = Path(folder) / 'legs'
            leg = staging / 'python-coverage-linux-attempt-1'
            (leg / 'adapters').mkdir(parents=True)
            (leg / 'artifact-identity.json').write_text(
                json.dumps(identity('python', 'linux', 7, 1, 'c0ffee')), encoding='utf-8')
            (leg / 'adapters' / 'python-coverage.json').write_text(
                json.dumps(_platform_report('c0ffee')), encoding='utf-8')
            destinations = {'linux': Path(folder) / 'linux', 'windows': Path(folder) / 'windows'}
            receipt = select(staging, 'python', 7, 1, 'c0ffee', executions, destinations)
            self.assertTrue((destinations['linux'] / 'adapters' / 'python-coverage.json').is_file())
            self.assertFalse(destinations['windows'].exists())
        self.assertEqual(['linux'], list(receipt['legs']))
        self.assertEqual(['windows'], [note['platform'] for note in receipt['notes']])


if __name__ == '__main__':
    unittest.main()
