"""The Windows statechart selection, run uninstrumented and checked by name.

CI's statechart-tests Windows leg and release validation both run `statechart_windows_tests.py`. A
stub stands in for node here and writes the TAP report a run would, so each case decides only the
by-name verdict over that report."""
import io
import json
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from statechart_windows_tests import run

_REPOSITORY = Path(__file__).resolve().parents[3]
_NAMES = json.loads((_REPOSITORY / 'DynaDocs.Tests/coverage/statechart-platforms.json').read_text(
    encoding='utf-8'))['windows_tests']['names']


class _Node:
    """Records the argv, writes `lines` as the run's TAP report, and exits with `code`."""

    def __init__(self, lines, code=0):
        self.lines, self.code, self.argv = lines, code, None

    def __call__(self, argv, cwd):
        self.argv, self.cwd = argv, cwd
        tap = next(item for item in argv if item.startswith('--test-reporter-destination=')
                   and item != '--test-reporter-destination=stdout').split('=', 1)[1]
        Path(tap).write_text(''.join(f'{line}\n' for line in self.lines), encoding='utf-8')
        return type('Completed', (), {'returncode': self.code})()


def _ok(names):
    return [f'ok {index} - {name}' for index, name in enumerate(names, 1)]


class WindowsStatechartSelectionTests(unittest.TestCase):
    def _run(self, node):
        with tempfile.TemporaryDirectory() as scratch, redirect_stdout(io.StringIO()), \
                redirect_stderr(io.StringIO()):
            return run(Path(scratch) / 'selection.tap', _REPOSITORY, node)

    def test_every_selected_case_passing_by_name_is_green(self):
        """Job: contract: DYD-1737, each name statechart-platforms.json selects ran once and passed"""
        node = _Node(_ok(_NAMES))

        self.assertEqual(0, self._run(node))
        self.assertEqual(_REPOSITORY / 'skills/engineering/statechart/scripts', node.cwd)
        self.assertIn('--test-reporter=tap', node.argv)
        self.assertNotIn('--experimental-test-coverage', node.argv)
        self.assertTrue(any(item.startswith('--test-name-pattern=') for item in node.argv))

    def test_a_renamed_case_fails_even_when_the_count_still_matches(self):
        """Job: contract: DYD-1737, a passing case that is not a selected name does not stand in for one"""
        node = _Node(_ok([*_NAMES[:-1], 'Windows some other case']))

        self.assertNotEqual(0, self._run(node))

    def test_a_missing_case_fails(self):
        """Job: contract: DYD-1737, a selected name that never ran fails"""
        self.assertNotEqual(0, self._run(_Node(_ok(_NAMES[:-1]))))

    def test_a_skipped_case_fails(self):
        """Job: contract: DYD-1737, a selected case that skipped instead of running fails"""
        lines = _ok(_NAMES)
        lines[0] += ' # SKIP'

        self.assertNotEqual(0, self._run(_Node(lines)))

    def test_a_failed_run_fails_even_when_every_selected_name_passed(self):
        """Job: contract: DYD-1737, node's own failure, such as an unselected case failing, stays red"""
        self.assertNotEqual(0, self._run(_Node(_ok(_NAMES), code=1)))

    def test_no_report_fails(self):
        """Job: contract: DYD-1737, a run that wrote no TAP report proves nothing"""
        def silent(argv, cwd):
            return type('Completed', (), {'returncode': 0})()

        self.assertNotEqual(0, self._run(silent))


if __name__ == '__main__':
    unittest.main()
