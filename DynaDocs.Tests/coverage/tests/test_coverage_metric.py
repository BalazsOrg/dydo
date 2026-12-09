"""Coverage is a metric, not a gate (DR 068 G1, DYD-2355).

`report coverage` measures it and `gate coverage` stays its alias through 4.0.0. A coverage row exits 1
only when its own tests fail and 2 only when it produces no report: unreached code, unmeasurable
files, sources absent from the campaign, modules without points and the static row's cognitive and
parameter limits all land in the report with exit 0. A platform union refuses reports of different
commits and fails on failed tests; a missing, partial or gapped platform report is a note."""
import contextlib
import io
import json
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


class CoverageWorkflowTests(unittest.TestCase):
    WORKFLOW = ROOT / '.github/workflows/coverage.yml'

    def steps(self):
        """Each workflow step's text, split at its `- name:` line."""
        text = self.WORKFLOW.read_text(encoding='utf-8')
        return [step for step in text.split('      - ')[1:] if step.startswith('name:')]

    def test_a_leg_that_produced_no_report_does_not_turn_its_job_red(self):
        """Job: contract: DR 068 G1, DYD-2355, each stack's coverage leg runs through coverage_leg.py,
        which keeps exit 2 off the job while failed tests and interruption stay red, and printing a
        report never decides the job"""
        steps = self.steps()
        legs = [step for step in steps if 'coverage_leg.py --stack' in step]
        self.assertEqual(['python', 'statechart', 'dotnet'],
                         [step.split('coverage_leg.py --stack ')[1].split()[0] for step in legs])
        self.assertFalse([step for step in steps if 'gap_check.py report coverage' in step or 'gap_check.py gate coverage' in step])
        prints = [step for step in steps if 'report.py' in step]
        self.assertEqual(3, len(prints))
        for step in legs:
            self.assertNotIn('continue-on-error', step)
        for step in prints:
            self.assertIn('continue-on-error: true', step)

    def test_the_leg_exit_keeps_only_failed_tests_and_interruption(self):
        """Job: contract: DR 068 G1, DYD-2355, a leg exits 0 when it produced no report, and keeps 1 for
        failed tests and 130 for an interruption"""
        import coverage_leg
        self.assertEqual([0, 1, 0, 130], [coverage_leg.leg_exit(code) for code in (0, 1, 2, 130)])
        for facade, job in ((2, 0), (1, 1), (130, 130)):
            with (self.subTest(facade=facade),
                  mock.patch.object(coverage_leg.subprocess, 'run',
                                    return_value=subprocess.CompletedProcess([], facade)) as launched,
                  contextlib.redirect_stdout(io.StringIO())):
                self.assertEqual(job, coverage_leg.main(['--stack', 'python']))
            self.assertEqual(['report', 'coverage', '--stack', 'python'], launched.call_args.args[0][2:])

    def test_printing_a_report_that_measured_nothing_does_not_crash(self):
        """Job: contract: DR 068 G1, DYD-2355, the print step renders a leg's exit-2 summary"""
        from report import render
        summary = {'stack': 'python', 'gate': 'coverage', 'exitCode': 2, 'measurementComplete': False,
                   'collectors': {'tools': {'interpreters': {}}, 'commands': []}, 'findings': [],
                   'gaps': [{'message': 'campaign incomplete'}], 'notes': []}
        self.assertIn('gap: <collector>: campaign incomplete', render(summary))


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

    def test_a_union_fails_when_a_platform_tests_failed(self):
        """Job: contract: DR 068 G1, DYD-2355, a union goes red on a platform's failed tests"""
        failed = _platform_report(self.commit, findings=[{'gate': 'functional', 'child_exit': 1}])
        code, union = self.union(failed, _platform_report(self.commit))
        self.assertEqual(1, code)
        self.assertEqual(['linux'], union['testsFailed'])

    def test_the_other_unions_note_a_missing_platform_report(self):
        """Job: contract: DR 068 G1, DYD-2355, the .NET and statechart unions note a missing platform
        report the same way"""
        import dotnet_platform
        import statechart_platform
        for module, stack in ((dotnet_platform, 'dotnet'), (statechart_platform, 'statechart')):
            with self.subTest(stack=stack):
                report = {**_platform_report(self.commit), 'stack': stack}
                denominator = [self.folder / 'denominator'] if stack == 'dotnet' else []
                union = module.verify_union(report, None, self.repo, *denominator)
                self.assertEqual(0, union['exitCode'])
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
