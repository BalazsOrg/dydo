"""The Windows statechart selection, run uninstrumented at `statechart_windows_tests.py`'s command line
(coverage-tools-statics.md Statechart platform measurement, DYD-1737).

Each case is a fixture project with its own map and package script. A stand-in `node` goes first on the
child PATH: like node, it fails on a test file that does not exist and needs the package folder as its
working folder; it then writes the TAP report the case plans and exits as planned. Each row decides the
by-name verdict over that report."""
import json
import os
import re
import subprocess
import sys
import unittest

from platform_fixtures import TOOLS, Scratch, write, write_json

NAMES = ['Windows job owns its child', 'TLC handshake fails early']
FILES = ['test/job.test.ts', 'test/tlc.test.ts']
PACKAGE = 'skills/engineering/statechart/scripts'

NODE = '''import json
import sys
from pathlib import Path
here = Path(__file__).resolve().parent
args = sys.argv[1:]
(here / 'node-calls.jsonl').open('a', encoding='utf-8').write(json.dumps({'argv': args, 'cwd': str(Path.cwd())}) + '\\n')
if not Path('package.json').is_file():
    sys.exit(9)
for item in args:
    if not item.startswith('-') and not Path(item).is_file():
        print(f'Could not find {item}', file=sys.stderr)
        sys.exit(1)
plan = json.loads((here / 'plan.json').read_text(encoding='utf-8'))
taps = [item.split('=', 1)[1] for item in args if item.startswith('--test-reporter-destination=')
        and item != '--test-reporter-destination=stdout']
if plan['lines'] is not None:
    for tap in taps:
        Path(tap).write_text(''.join(line + '\\n' for line in plan['lines']), encoding='utf-8')
sys.exit(plan['exit'])
'''


def ok(names):
    return [f'ok {index} - {name}' for index, name in enumerate(names, 1)]


@unittest.skipUnless(os.name == 'posix', 'the stand-in node is a script started through its shebang')
class WindowsStatechartRunTests(unittest.TestCase):
    def setUp(self):
        self.scratch = Scratch(self)
        self.root = self.scratch.folder('project')
        write_json(self.root / 'DynaDocs.Tests/coverage/statechart-platforms.json', {
            'schema': 1, 'neutral': 'linux', 'native': {},
            'windows_tests': {'reason': 'they reach the Windows job guard', 'tests': FILES, 'names': NAMES}})
        write_json(self.root / PACKAGE / 'package.json', {'scripts': {'test': 'node --test test/*.test.ts'}})
        for name in [*FILES, 'test/posix.test.ts']:
            write(self.root / PACKAGE / name, "import test from 'node:test';\n")
        self.scratch.program('node', NODE)

    def run_selection(self, lines, exit_code=0):
        write_json(self.scratch.path / 'bin' / 'plan.json', {'lines': lines, 'exit': exit_code})
        self.runs = getattr(self, 'runs', 0) + 1
        tap = self.scratch.folder(f'report-{self.runs}') / 'selection.tap'
        return subprocess.run([sys.executable, '-E', '-s', str(TOOLS / 'statechart_windows_tests.py'), str(tap)],
                              cwd=self.root, env=self.scratch.environment(),
                              capture_output=True, text=True, timeout=120)

    def calls(self):
        log = self.scratch.path / 'bin' / 'node-calls.jsonl'
        return [json.loads(line) for line in log.read_text(encoding='utf-8').splitlines()]

    def test_every_selected_case_passing_once_by_name_passes(self):
        """Job: contract: coverage-tools-statics.md, Windows runs the map's test files in the package, filtered
        to its exact names, and passes when each named case appears once and passes"""
        run = self.run_selection(ok(NAMES))
        self.assertEqual(0, run.returncode, run.stderr)
        [call] = self.calls()
        self.assertEqual(str((self.root / PACKAGE).resolve()), call['cwd'])
        self.assertEqual(FILES, [item for item in call['argv'] if not item.startswith('-')])
        self.assertIn('--test-reporter=tap', call['argv'])

    def test_the_name_filter_matches_exactly_the_selected_names(self):
        """Job: contract: coverage-tools-statics.md, the run is filtered to the map's exact names: a name that only
        contains, extends or is a prefix of a selected one does not run"""
        self.run_selection(ok(NAMES))
        [pattern] = [item.split('=', 1)[1] for item in self.calls()[0]['argv']
                     if item.startswith('--test-name-pattern=')]
        for name in NAMES:
            self.assertRegex(name, pattern)
        for other in ('Windows job owns its child twice', 'TLC handshake', 'a TLC handshake fails early',
                      'TLC handshake fails early (slow)'):
            self.assertIsNone(re.search(pattern, other), other)

    def test_a_selected_case_that_did_not_run_once_and_pass_fails_the_run(self):
        """Job: contract: coverage-tools-statics.md, every named case must appear once and pass, with no skip:
        a missing, renamed, skipped, failed or repeated case fails, though node passed"""
        cases = {'missing': ok(NAMES[:1]),
                 'renamed, same count': ok([NAMES[0], 'TLC handshake fails late']),
                 'skipped': [*ok(NAMES[:1]), f'ok 2 - {NAMES[1]} # SKIP'],
                 'failed': [*ok(NAMES[:1]), f'not ok 2 - {NAMES[1]}'],
                 'twice': ok([*NAMES, NAMES[1]])}
        for name, lines in cases.items():
            with self.subTest(name):
                self.assertNotEqual(0, self.run_selection(lines).returncode)

    def test_a_failed_node_run_or_a_missing_report_fails_the_run(self):
        """Job: contract: DYD-1737, node's own failure stays red when every selected name passed, and a run that
        wrote no TAP report proves nothing"""
        self.assertNotEqual(0, self.run_selection(ok(NAMES), exit_code=1).returncode)
        self.assertNotEqual(0, self.run_selection(None).returncode)


if __name__ == '__main__':
    unittest.main()
