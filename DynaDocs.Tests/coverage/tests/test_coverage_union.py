"""Coverage is a metric, not a gate (DR 068 G1, DYD-2355): the platform coverage union.

A platform union refuses only reports of different commits; failed tests and a missing, partial or
gapped platform report are notes. Split from test_coverage_metric.py by responsibility."""
import contextlib
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from coverage_case import case_directory
from coverage_metric_fixtures import bounded_environment

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))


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
        """A clean pinned checkout: the commit every same-candidate report below measured. For the whole
        case every Git call, the fixture's and the union's own, runs in a bounded environment: no
        inherited GIT_* variable, user or system configuration, home or temp folder, so each acts on
        this checkout and nowhere else (DYD-3555 round 4, DYD-3562 round 5)."""
        folder = case_directory()
        self.addCleanup(folder.cleanup)
        self.folder = Path(folder.name).resolve()
        environment = mock.patch.dict(os.environ, bounded_environment(self.folder), clear=True)
        environment.start()
        self.addCleanup(environment.stop)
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

    def test_the_union_refuses_untracked_inputs_even_when_git_hides_them(self):
        """Job: trap: DYD-5511 status.showUntrackedFiles hid a dirty checkout from the platform union"""
        _git(self.repo, 'config', '--local', 'status.showUntrackedFiles', 'no')
        report = _platform_report(self.commit)
        self.assertEqual(0, self.union(report, report)[0])

        (self.repo / 'fixture.py').write_text('value = 1\n')

        self.assertEqual(2, self.union(report, report)[0])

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
