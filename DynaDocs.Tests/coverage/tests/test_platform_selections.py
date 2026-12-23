"""The Python and statechart platform selections: which platform owns each point, and which maps are refused
(coverage-tools-platforms.md, testing-measurements.md, coverage-tools-statics.md).

Each fixture project holds its own selection file; one row reads the repository's own Python map, to hold it to
the sources it names. The unions that compare a platform's portion with a partition rebuilt from the candidate
need coverage.py or the TypeScript walker, and belong to DYD-3389 and DYD-3390."""
import json
import unittest

from platform_fixtures import REPOSITORY, Scratch, lf_sha256, write, write_json

PYTHON_SELECTION = 'DynaDocs.Tests/coverage/python-platforms.json'
MIXED = 'tools/mixed.py'
MIXED_SOURCE = ('import sys\n'
                '\n'
                '\n'
                'def shared():\n'
                '    return 1\n'
                '\n'
                '\n'
                'def native_only():\n'
                '    if sys.platform:\n'
                '        return 2\n'
                '    return 3\n')
PLAIN = 'tools/plain.py'
PLAIN_SOURCE = 'def plain():\n    return 0\n'


def python_selection(**rule):
    return {'schema': 1, 'neutral': 'linux',
            'native': {MIXED: {'sha256': lf_sha256(MIXED_SOURCE), 'windows': ['native_only'], **rule}}}


def python_modules():
    """The joined modules a Python campaign measured: one mixed, one neutral."""
    def method(name, line, body, kind='FunctionDef'):
        return {'id': f'{name}:{line}', 'kind': kind, 'line': line, 'body_lines': dict.fromkeys(body, 1),
                'covered': len(body), 'total': len(body)}
    return [{'path': MIXED, 'lines': dict.fromkeys(['1', '4', '5', '8', '9', '10', '11'], 1),
             'branches': {'9:10': 1, '9:11': 0},
             'methods': [method('shared', 4, ['5']), method('native_only', 8, ['9', '10', '11']),
                         method('<module>', 1, ['1', '4', '8'], 'module')]},
            {'path': PLAIN, 'lines': {'1': 1, '2': 1}, 'branches': {},
             'methods': [method('plain', 1, ['2']), method('<module>', 1, ['1'], 'module')]}]


def python_project(case, selection=None, newline='\n'):
    root = Scratch(case).folder('project')
    write(root / MIXED, MIXED_SOURCE, newline)
    write(root / PLAIN, PLAIN_SOURCE, newline)
    if selection is not False:
        write_json(root / PYTHON_SELECTION, python_selection() if selection is None else selection)
    return root


def portion(modules, path):
    return next((module for module in modules if module['path'] == path), None)


class PythonPartitionTests(unittest.TestCase):
    def test_a_named_callable_is_windows_and_every_unnamed_point_stays_on_linux(self):
        """Job: contract: testing-measurements.md Python platform coverage, a mixed module's named Windows
        callable and its points are Windows's; its neutral remainder and every unnamed module are Linux's"""
        from python_platform import scope
        root = python_project(self)
        linux = scope(root, python_modules(), 'linux')[0]
        windows = scope(root, python_modules(), 'windows')[0]
        self.assertEqual(['8', '9', '10', '11'], list(portion(windows, MIXED)['lines']))
        self.assertEqual(['9:10', '9:11'], list(portion(windows, MIXED)['branches']))
        self.assertEqual(['1', '4', '5'], list(portion(linux, MIXED)['lines']))
        self.assertEqual({}, portion(linux, MIXED)['branches'])
        self.assertEqual(['shared:4', '<module>:1'], [method['id'] for method in portion(linux, MIXED)['methods']])
        self.assertEqual(['native_only:8', '<module>:1'],
                         [method['id'] for method in portion(windows, MIXED)['methods']])
        self.assertEqual(['1', '2'], list(portion(linux, PLAIN)['lines']))
        self.assertIsNone(portion(windows, PLAIN))

    def test_the_module_body_splits_between_the_platforms_by_line(self):
        """Job: contract: coverage-tools-platforms.md, every unnamed point in a mixed module stays Linux-owned, so
        the module's own body points split by the line that owns them"""
        from python_platform import scope
        root = python_project(self)
        for platform, body in (('linux', ['1', '4']), ('windows', ['8'])):
            with self.subTest(platform):
                [module_entry] = [method for method in portion(scope(root, python_modules(), platform)[0],
                                                               MIXED)['methods'] if method['kind'] == 'module']
                self.assertEqual(body, list(module_entry['body_lines']))
                self.assertEqual(len(body), module_entry['total'])

    def test_the_receipt_holds_every_source_hash_the_selection_hash_and_every_points_owner(self):
        """Job: contract: coverage-tools-platforms.md, the receipt includes all source hashes, the reviewed
        selection hash and the ownership of every line, branch, callable and callable body point"""
        from python_platform import scope
        receipt = scope(python_project(self), python_modules(), 'windows')[1]
        self.assertEqual({MIXED: lf_sha256(MIXED_SOURCE), PLAIN: lf_sha256(PLAIN_SOURCE)}, receipt['sources'])
        mixed = receipt['denominators'][MIXED]
        self.assertEqual({'1': 'linux', '4': 'linux', '5': 'linux', '8': 'windows', '9': 'windows', '10': 'windows',
                          '11': 'windows'}, mixed['lines'])
        self.assertEqual({'9:10': 'windows', '9:11': 'windows'}, mixed['branches'])
        self.assertEqual({'shared:4': ['linux'], 'native_only:8': ['windows'], '<module>:1': ['linux', 'windows']},
                         mixed['methods'])
        self.assertEqual({'shared:4': {'5': 'linux'}, 'native_only:8': {'9': 'windows', '10': 'windows', '11': 'windows'},
                          '<module>:1': {'1': 'linux', '4': 'linux', '8': 'windows'}}, mixed['bodies'])
        self.assertEqual({'1': 'linux', '2': 'linux'}, receipt['denominators'][PLAIN]['lines'])
        again = scope(python_project(self), python_modules(), 'linux')[1]['selection_sha256']
        other = scope(python_project(self, python_selection(windows=['shared', 'native_only'])), python_modules(),
                      'windows')[1]['selection_sha256']
        self.assertEqual(receipt['selection_sha256'], again)
        self.assertNotEqual(receipt['selection_sha256'], other)

    def test_a_crlf_checkout_of_the_pinned_source_is_the_same_source(self):
        """Job: contract: coverage-tools-platforms.md, the mixed-source entries pin the normalized source bytes, so
        a CRLF checkout loads and pins the same source as an LF one"""
        from python_platform import scope
        receipts = [scope(python_project(self, newline=newline), python_modules(), 'linux')[1]['sources']
                    for newline in ('\n', '\r\n')]
        self.assertEqual(receipts[0], receipts[1])
        self.assertEqual(lf_sha256(MIXED_SOURCE), receipts[0][MIXED])

    def test_a_selection_that_does_not_match_the_sources_is_refused(self):
        """Job: contract: coverage-tools-platforms.md, source drift, a named callable the source lacks, a module
        outside the inventory and an unsupported platform are refused"""
        from python_platform import load_selection
        paths = [MIXED, PLAIN]
        cases = {'drift': (python_selection(sha256=lf_sha256(MIXED_SOURCE + '#\n')), paths, 'linux'),
                 'callable missing': (python_selection(windows=['native_only', 'gone']), paths, 'linux'),
                 'module outside the inventory': (python_selection(), [PLAIN], 'linux'),
                 'unsupported platform': (python_selection(), paths, 'darwin')}
        for name, (selection, inventory, platform) in cases.items():
            root = python_project(self, selection)
            with self.subTest(name), self.assertRaises(ValueError):
                load_selection(root, inventory, platform)

    def test_the_repositorys_own_selection_matches_the_sources_it_names(self):
        """Job: trap: DYD-971, run_tests.py changed on 2026-12-12 without its pin, so every Python coverage report
        was refused for source drift until 2026-12-23, and no check said so"""
        from python_platform import load_selection
        live = json.loads((REPOSITORY / PYTHON_SELECTION).read_text(encoding='utf-8'))
        for path, rule in live['native'].items():
            with self.subTest(path):
                load_selection(REPOSITORY, [path], 'linux', {**live, 'native': {path: rule}})

    def test_a_missing_or_drifted_selection_stops_the_python_row_before_its_campaign_starts(self):
        """Job: contract: coverage-tools-platforms.md, a missing selection, source drift and callable drift fail
        before the suite starts: the campaign makes no output"""
        import types
        from unittest import mock
        import gate_adapter
        # A campaign that started would import coverage.py first, which this host may lack; this stand-in lets
        # it reach its first write, the output folder, so a start shows on any host.
        stand_in = types.ModuleType('coverage')
        stand_in.__version__ = '7.16.0'
        cases = {'missing selection': False,
                 'source drift': python_selection(sha256=lf_sha256(MIXED_SOURCE + '#\n')),
                 'callable drift': python_selection(windows=['native_only', 'gone'])}
        for name, selection in cases.items():
            with self.subTest(name):
                root = python_project(self, selection)
                inventory = write_json(root.parent / 'inventory.json', {'schema': 1, 'projects': [], 'sources': [
                    {'path': path, 'language': 'python', 'role': 'target'} for path in (MIXED, PLAIN)]})
                with mock.patch.dict('sys.modules', {'coverage': stand_in}):
                    with self.assertRaises(Exception):
                        gate_adapter.collect_python_coverage(root, root.parent / 'run' / 'raw', inventory)
                self.assertFalse((root.parent / 'run').exists(), 'the campaign made its output')


STATECHART_SELECTION = 'DynaDocs.Tests/coverage/statechart-platforms.json'
CLI = 'skills/engineering/statechart/scripts/cli.ts'
CLI_SOURCE = ('export function run() {\n'
              '  const stop = () => 1;\n'
              '  return stop();\n'
              '}\n'
              'export function plain() {\n'
              '  return 0;\n'
              '}\n')
HELPER = 'skills/engineering/statechart/scripts/helper.ts'


def statechart_selection(**rule):
    return {'schema': 1, 'neutral': 'linux',
            'windows_tests': {'reason': 'they reach run', 'tests': ['test/a.test.ts'], 'names': ['runs']},
            'native': {CLI: {'sha256': lf_sha256(CLI_SOURCE), 'windows': ['cli.ts::run'], **rule}}}


def statechart_modules():
    """The joined modules a statechart campaign measured: the CLI, with a callback nested in `run`, and a helper."""
    def method(name, line, end, body, kind='callable'):
        return {'id': f'cli.ts::{name}', 'kind': kind, 'line': line, 'end_line': end,
                'body_lines': dict.fromkeys(body, 1), 'covered': len(body), 'total': len(body)}
    return [{'path': CLI, 'lines': dict.fromkeys(['1', '2', '3', '5', '6'], 1), 'branches': {'3:0': 1, '6:0': 0},
             'methods': [method('run', 1, 4, ['2', '3']), method('run/stop', 2, 2, ['2']),
                         method('plain', 5, 7, ['6']), method('<module>', 1, 7, ['1', '5'], 'module')]},
            {'path': HELPER, 'lines': {'1': 1}, 'branches': {},
             'methods': [{'id': 'helper.ts::<module>', 'kind': 'module', 'line': 1, 'end_line': 1,
                          'body_lines': {'1': 1}, 'covered': 1, 'total': 1}]}]


def statechart_project(case, selection=None):
    root = Scratch(case).folder('project')
    write(root / CLI, CLI_SOURCE)
    write(root / HELPER, 'export const helper = 1;\n')
    write_json(root / STATECHART_SELECTION, statechart_selection() if selection is None else selection)
    return root


class StatechartPartitionTests(unittest.TestCase):
    def test_a_declared_callable_and_its_nested_bodies_are_windows_and_the_rest_stays_on_linux(self):
        """Job: contract: coverage-tools-statics.md Statechart platform measurement, a declared callable includes
        its nested bodies; all remaining points stay on Linux, without splitting or excluding modules"""
        from statechart_platform import scope
        root = statechart_project(self)
        linux = scope(root, statechart_modules(), 'linux')[0]
        windows = scope(root, statechart_modules(), 'windows')[0]
        self.assertEqual(['1', '2', '3'], list(portion(windows, CLI)['lines']))
        self.assertEqual(['3:0'], list(portion(windows, CLI)['branches']))
        self.assertEqual(['cli.ts::run', 'cli.ts::run/stop', 'cli.ts::<module>'],
                         [method['id'] for method in portion(windows, CLI)['methods']])
        self.assertEqual(['5', '6'], list(portion(linux, CLI)['lines']))
        self.assertEqual(['cli.ts::plain', 'cli.ts::<module>'],
                         [method['id'] for method in portion(linux, CLI)['methods']])
        self.assertEqual(['1'], list(portion(linux, HELPER)['lines']))
        self.assertIsNone(portion(windows, HELPER))

    def test_the_receipt_pins_every_source_and_every_points_owner(self):
        """Job: contract: coverage-tools-statics.md, the report records source digests, the selection digest and
        every point's owner"""
        from statechart_platform import scope
        receipt = scope(statechart_project(self), statechart_modules(), 'windows')[1]
        self.assertEqual({CLI: lf_sha256(CLI_SOURCE), HELPER: lf_sha256('export const helper = 1;\n')},
                         receipt['sources'])
        cli = receipt['denominators'][CLI]
        self.assertEqual({'1': 'windows', '2': 'windows', '3': 'windows', '5': 'linux', '6': 'linux'}, cli['lines'])
        self.assertEqual({'3:0': 'windows', '6:0': 'linux'}, cli['branches'])
        self.assertEqual({'cli.ts::run': ['windows'], 'cli.ts::run/stop': ['windows'], 'cli.ts::plain': ['linux'],
                          'cli.ts::<module>': ['linux', 'windows']}, cli['methods'])
        self.assertEqual({'1': 'windows', '5': 'linux'}, cli['bodies']['cli.ts::<module>'])
        self.assertEqual({'2': 'windows', '3': 'windows'}, cli['bodies']['cli.ts::run'])
        self.assertEqual({'1': 'linux'}, receipt['denominators'][HELPER]['lines'])
        again = scope(statechart_project(self), statechart_modules(), 'linux')[1]['selection_sha256']
        other = scope(statechart_project(self, statechart_selection(windows=['cli.ts::plain'])),
                      statechart_modules(), 'windows')[1]['selection_sha256']
        self.assertEqual(receipt['selection_sha256'], again)
        self.assertNotEqual(receipt['selection_sha256'], other)

    def test_a_map_that_does_not_match_the_measured_sources_is_refused(self):
        """Job: contract: coverage-tools-statics.md, the map pins each source's SHA-256 and exact walker callable
        identities, so drift, a callable the walker did not find, a module not measured and an unsupported
        platform are refused"""
        from statechart_platform import scope
        cases = {'drift': (statechart_selection(sha256=lf_sha256(CLI_SOURCE + '//\n')), statechart_modules(), 'linux'),
                 'callable missing': (statechart_selection(windows=['cli.ts::gone']), statechart_modules(), 'linux'),
                 'module not measured': (statechart_selection(), statechart_modules()[1:], 'linux'),
                 'unsupported platform': (statechart_selection(), statechart_modules(), 'darwin')}
        for name, (selection, modules, platform) in cases.items():
            root = statechart_project(self, selection)
            with self.subTest(name), self.assertRaises(ValueError):
                scope(root, modules, platform)

    def test_linux_runs_the_full_package_suite(self):
        """Job: contract: coverage-tools-statics.md, Linux runs the full package suite: its test arguments are
        the package script's own"""
        from statechart_platform import test_arguments
        arguments = ['--test', 'test/*.test.ts']
        self.assertEqual(arguments, test_arguments(list(arguments), statechart_selection(), 'linux'))


if __name__ == '__main__':
    unittest.main()
