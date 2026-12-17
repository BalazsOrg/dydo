"""The .NET platform union at its command line: each platform's portion against the denominator rebuilt
from the clean candidate (coverage-tools-platforms.md).

`dotnet_platform.py` and the modules it imports are copied beside a stand-in `csharp_coverage.py`, the
campaign it starts to rebuild the zero-hit denominator. The stand-in accepts only the denominator call
the real campaign takes, with absolute paths, and runs no suite. The refusals every platform union shares
(a foreign or dirty commit) belong to the union module's own rows, not to these."""
import json
import shutil
import subprocess
import sys
import unittest

from platform_fixtures import TOOLS, Scratch, write, write_json
from test_dotnet_platform_selection import FACTS, SELECTION_PATH, SOURCE, SOURCE_PATH, native_join, selection

STAND_IN = '''import json
import sys
from pathlib import Path
args = sys.argv[1:]
if (len(args) != 5 or args[0] != '--denominator' or args[1] != '--root' or args[3] != '--result-root'
        or not Path(args[2]).is_absolute() or not Path(args[4]).is_absolute()):
    sys.exit(64)
here = Path(__file__).resolve().parent
(here / 'calls.jsonl').open('a', encoding='utf-8').write(json.dumps(args) + '\\n')
plan = here / 'denominator.json'
if not plan.exists():
    sys.exit(1)
plan = json.loads(plan.read_text(encoding='utf-8'))
output = Path(args[4])
output.mkdir(parents=True, exist_ok=True)
(output / 'joined.json').write_text(json.dumps({'modules': plan['modules']}), encoding='utf-8')
(output / 'source-facts-dydo.json').write_text(json.dumps({'files': plan['files']}), encoding='utf-8')
(output / 'source-facts-GateMetrics.json').write_text(json.dumps({'files': []}), encoding='utf-8')
'''


class DotnetUnionTests(unittest.TestCase):
    def setUp(self):
        self.scratch = Scratch(self)
        self.root = self.scratch.folder('candidate')
        write(self.root / SOURCE_PATH, SOURCE)
        write_json(self.root / SELECTION_PATH, selection())
        self.commit = self.scratch.commit(self.root)
        self.tools = self.scratch.folder('tools')
        for name in ('dotnet_platform.py', 'coverage_union.py', 'gate_policy.py'):
            shutil.copy2(TOOLS / name, self.tools / name)
        (self.tools / 'csharp_coverage.py').write_text(STAND_IN, encoding='utf-8')

    def denominator(self, modules=None):
        write_json(self.tools / 'denominator.json',
                   {'modules': native_join() if modules is None else modules, 'files': FACTS})

    def report(self, platform, tests=None, change=None, reviewed=None):
        """The platform leg's coverage report, as its collector writes it for the candidate: by default
        with a selected-test count on Windows only, under the candidate's own selection."""
        from dotnet_platform import scope
        modules, receipt = scope(self.root, native_join(), FACTS, platform, reviewed)
        if platform == 'windows' if tests is None else tests:
            receipt['tests'] = {'passed': 1, 'total': 1}
        if change:
            change(modules, receipt)
        report = {'schema': 1, 'stack': 'dotnet', 'gate': 'coverage',
                  'candidate': {'commit': self.commit, 'dirty': False},
                  'collectors': {'csharp-coverage': {'facts': {'modules': modules, 'platform_selection': receipt}}},
                  'findings': [], 'gaps': [], 'notes': []}
        return write_json(self.scratch.path / f'{platform}.json', report)

    def union(self, linux, windows):
        output = self.scratch.path / 'union'
        run = subprocess.run([sys.executable, '-E', '-s', str(self.tools / 'dotnet_platform.py'), '--linux', str(linux),
                              '--windows', str(windows), '--output', str(output), '--root', str(self.root)],
                             cwd=self.scratch.path, env=self.scratch.environment(),
                             capture_output=True, text=True, timeout=120)
        self.assertEqual(0, run.returncode, run.stderr)
        return json.loads((output / 'union.json').read_text(encoding='utf-8'))

    def calls(self):
        path = self.tools / 'calls.jsonl'
        return [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines()] if path.exists() else []

    def test_two_portions_that_hold_exactly_their_platforms_points_combine(self):
        """Job: contract: coverage-tools-platforms.md, the union rebuilds the clean candidate's denominator
        without running a suite, and each report holding exactly its platform's points, under the same hashes
        and owners, with a selected-test count on Windows only, combines with no note"""
        self.denominator()
        union = self.union(self.report('linux'), self.report('windows'))
        self.assertEqual(self.commit, union['commit'])
        self.assertEqual(['linux', 'windows'], sorted(union['platforms']))
        self.assertEqual([], union['notes'])
        self.assertEqual(1, len(self.calls()))
        self.assertEqual(str(self.root), self.calls()[0][2])

    def test_a_portion_that_is_not_its_platforms_share_is_a_note(self):
        """Job: contract: coverage-tools-platforms.md, a report that does not hold exactly its platform's lines,
        branches and callables, or a Windows report without its selected-test count, is a note and the union
        still exits 0"""
        def drop_line(modules, _receipt):
            modules[0]['lines'].clear()

        def extra_branch(modules, _receipt):
            modules[0]['branches'][f'{SOURCE_PATH}:5:0:0:1:0'] = 0

        def drop_callable(modules, _receipt):
            modules[0]['methods'].clear()

        cases = {'Windows without its test count': ('windows', {'tests': False}),
                 'a line missing': ('windows', {'change': drop_line}),
                 'a branch of the other platform': ('windows', {'change': extra_branch}),
                 'a callable missing': ('windows', {'change': drop_callable}),
                 'Linux with a test count': ('linux', {'tests': True})}
        self.assert_noted(cases)

    def test_a_receipt_unlike_the_rebuilt_one_is_a_note(self):
        """Job: contract: coverage-tools-platforms.md, a report must hold its platform's points under the same
        source and selection hashes and owners as the rebuilt denominator: a different source hash, line owner,
        branch owner or selection is a note"""
        def source_hash(_modules, receipt):
            receipt['sources'][SOURCE_PATH] = '0' * 64

        def line_owner(_modules, receipt):
            receipt['denominators'][SOURCE_PATH]['lines']['4'] = 'linux'

        def branch_owner(_modules, receipt):
            receipt['denominators'][SOURCE_PATH]['branches'][f'{SOURCE_PATH}:4:0:0:1:0'] = 'linux'

        self.assert_noted({'a source hash': ('windows', {'change': source_hash}),
                           'a line owner': ('windows', {'change': line_owner}),
                           'a branch owner': ('linux', {'change': branch_owner}),
                           'another selection': ('windows', {'reviewed': selection(
                               windows_tests={'reason': 'another reason',
                                              'tests': selection()['windows_tests']['tests']})})})

    def assert_noted(self, cases):
        """Each case changes one platform's report; that platform alone is a note and is not combined."""
        for name, (platform, options) in cases.items():
            with self.subTest(name):
                self.denominator()
                linux, windows = self.report('linux'), self.report('windows')
                if platform == 'linux':
                    linux = self.report('linux', **options)
                else:
                    windows = self.report('windows', **options)
                union = self.union(linux, windows)
                self.assertEqual([platform], [note['platform'] for note in union['notes']])
                self.assertNotIn(platform, union['platforms'])

    def test_a_denominator_that_cannot_be_rebuilt_is_a_note(self):
        """Job: contract: coverage-tools-platforms.md, a denominator that cannot be rebuilt is a note, and the
        union still exits 0 with no platform combined"""
        union = self.union(self.report('linux'), self.report('windows'))
        self.assertEqual({}, union['platforms'])
        self.assertEqual(1, len(union['notes']))

    def test_a_portion_whose_denominator_differs_from_the_rebuilt_one_is_a_note(self):
        """Job: contract: coverage-tools-platforms.md, a point removed from both reports still differs from the
        rebuilt denominator, so each portion is a note"""
        rebuilt = native_join()
        rebuilt[0]['lines']['6'] = 0
        rebuilt[0]['body_owners'][2]['lines'].append('6')
        self.denominator(rebuilt)
        union = self.union(self.report('linux'), self.report('windows'))
        self.assertEqual(['linux', 'windows'], sorted(note['platform'] for note in union['notes']))
        self.assertEqual({}, union['platforms'])


if __name__ == '__main__':
    unittest.main()
