"""The reviewed .NET platform selection: loading it, finding its Windows tests, partitioning a native join,
and judging a selected or whole-suite Windows run (coverage-tools-platforms.md, DYD-1738).

Each fixture project holds its own `DynaDocs.Tests/coverage/dotnet-platforms.json`; the live selection
is never read, since other work edits it."""
import json
import unittest

from platform_fixtures import Scratch, lf_sha256, write, write_json

SELECTION_PATH = 'DynaDocs.Tests/coverage/dotnet-platforms.json'
SOURCE_PATH = 'Services/Native.cs'
SOURCE = ('namespace Demo;\n'
          'class Native\n'
          '{\n'
          '    void Run() { Go(() => 1); }\n'
          '    void Plain() { }\n'
          '}\n')
TEST = 'DynaDocs.Tests.Demo.NativeTests.Runs'
OTHER = 'DynaDocs.Tests.Demo.NativeTests.Waits'
_TRX = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'


def selection(**changes):
    value = {'schema': 1, 'neutral': 'linux',
             'windows_tests': {'reason': 'they reach Native.Run', 'tests': [TEST]},
             'native': {SOURCE_PATH: {'sha256': lf_sha256(SOURCE), 'windows': ['Run']}}}
    value.update(changes)
    return value


def project(case, value=None, newline='\n'):
    """A project with Native.cs and its selection, and a stand-in campaign that marks it was started."""
    scratch = Scratch(case)
    root = scratch.folder('project')
    write(root / SOURCE_PATH, SOURCE, newline)
    if value is not False:
        write_json(root / SELECTION_PATH, selection() if value is None else value)
    write(root / 'DynaDocs.Tests/coverage/run_tests.py',
          'from pathlib import Path\nPath(__file__).with_name("campaign-started").touch()\n')
    return root


def _trx(*rows):
    """A TRX holding each (method, outcome) row; rows of one method share its definition, as a theory's do."""
    ids = {method: f'id-{index}' for index, method in enumerate(dict.fromkeys(method for method, _ in rows))}
    definitions = ''.join(
        f'<UnitTest name="{method}" id="{test_id}"><TestMethod className="{method.rsplit(".", 1)[0]}"'
        f' name="{method.rsplit(".", 1)[1]}" /></UnitTest>' for method, test_id in ids.items())
    results = ''.join(f'<UnitTestResult testId="{ids[method]}" testName="{method}" outcome="{outcome}" />'
                      for method, outcome in rows)
    return (f'<TestRun xmlns="{_TRX}"><TestDefinitions>{definitions}</TestDefinitions>'
            f'<Results>{results}</Results></TestRun>').encode('utf-8')


class LoadingTests(unittest.TestCase):
    def test_a_reviewed_selection_loads_on_both_platforms_and_from_a_crlf_checkout(self):
        """Job: contract: coverage-tools-platforms.md, a selection pinning its sources' SHA-256 with line endings
        normalized to LF loads on Linux and Windows, from an LF or a CRLF checkout of the same source"""
        from dotnet_platform import load_selection
        for newline in ('\n', '\r\n'):
            root = project(self, newline=newline)
            for platform in ('linux', 'windows'):
                with self.subTest(newline=repr(newline), platform=platform):
                    self.assertEqual(['Run'], load_selection(root, platform)['native'][SOURCE_PATH]['windows'])

    def test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts(self):
        """Job: contract: coverage-tools-platforms.md, a missing or drifted selection, or a Windows test entry
        without its reason or with a test that is not fully qualified, fails before the campaign starts"""
        import gate_adapter
        cases = {'missing selection': False,
                 'drifted source': selection(native={SOURCE_PATH: {'sha256': lf_sha256(SOURCE + '//\n'),
                                                                   'windows': ['Run']}}),
                 'no reason': selection(windows_tests={'reason': '', 'tests': [TEST]}),
                 'unqualified test': selection(windows_tests={'reason': 'why', 'tests': ['Runs']})}
        for name, value in cases.items():
            with self.subTest(name):
                root = project(self, value)
                inventory = write_json(root.parent / 'inventory.json', {'schema': 1, 'sources': [], 'projects': []})
                try:
                    gate_adapter.collect_dotnet_coverage(root, root.parent / 'run' / 'raw', inventory)
                    raised = None
                except Exception as error:  # the campaign's own failure would show here too
                    raised = error
                self.assertFalse((root / 'DynaDocs.Tests/coverage/campaign-started').exists(), 'the campaign started')
                self.assertIsInstance(raised, ValueError)

    def test_an_unsupported_platform_is_refused(self):
        """Job: contract: coverage-tools-platforms.md, an unsupported platform fails before the campaign starts;
        the native platform of a macOS host is none"""
        from dotnet_platform import load_selection
        root = project(self)
        for platform in (None, 'darwin'):
            with self.subTest(platform=platform), self.assertRaises(ValueError):
                load_selection(root, platform)


class WindowsTestDiscoveryTests(unittest.TestCase):
    def declared(self, *placements):
        root = project(self)
        for index, (namespace, cls) in enumerate(placements):
            write(root / f'DynaDocs.Tests/Demo/File{index}.cs',
                  f'namespace {namespace};\npublic class {cls}\n{{\n    [Fact]\n    public void Runs() {{ }}\n}}\n')
        return root

    def test_each_selected_windows_test_is_found_where_it_is_declared_once(self):
        """Job: contract: coverage-tools-platforms.md, a selected test declared exactly once in its class is
        found in its file"""
        from dotnet_platform import discover_windows_tests
        root = self.declared(('DynaDocs.Tests.Demo', 'NativeTests'), ('DynaDocs.Tests.Other', 'NativeTests'))
        self.assertEqual({TEST: 'DynaDocs.Tests/Demo/File0.cs'}, discover_windows_tests(root, selection()))

    def test_a_selected_windows_test_not_declared_exactly_once_in_its_class_is_refused(self):
        """Job: contract: coverage-tools-platforms.md, a selected test declared twice, nowhere, or only in
        another class fails"""
        from dotnet_platform import discover_windows_tests
        cases = {'twice': [('DynaDocs.Tests.Demo', 'NativeTests')] * 2, 'nowhere': [],
                 'another class': [('DynaDocs.Tests.Demo', 'PlainTests')]}
        for name, placements in cases.items():
            with self.subTest(name), self.assertRaises(ValueError):
                discover_windows_tests(self.declared(*placements), selection())


def native_join():
    """The campaign's unpartitioned join of Native.cs: Run's body with its lambda, and Plain's."""
    run, plain = 'Demo/Native::Run|()', 'Demo/Native::Plain|()'
    method = {'kind': 'method', 'cc': 1, 'cognitive': 0, 'parameters': 0, 'constructor': False, 'total': 1}
    return [{'path': SOURCE_PATH, 'lines': {'4': 1, '5': 0},
             'branches': {f'{SOURCE_PATH}:4:0:0:1:0': 1, f'{SOURCE_PATH}:5:0:0:1:0': 0},
             'methods': [{**method, 'id': run, 'line': 4, 'end_line': 4},
                         {**method, 'id': plain, 'line': 5, 'end_line': 5}],
             'body_owners': [{'key': run, 'logical': None, 'lines': ['4']},
                             {'key': 'Demo/Native/<>c::<Run>b__0_0|()', 'lines': ['4'],
                              'logical': {'path': SOURCE_PATH, 'id': run}},
                             {'key': plain, 'logical': None, 'lines': ['5']}]}]


FACTS = [{'path': SOURCE_PATH, 'methods': [{'type': 'Demo.Native', 'member': 'Run'},
                                           {'type': 'Demo.Native', 'member': 'Plain'}]}]


class PartitionTests(unittest.TestCase):
    def test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it(self):
        """Job: contract: coverage-tools-platforms.md, a named member's lines, branches and callable, its lambda
        body included, are Windows's; every other point stays on Linux, and the receipt names each point's owner"""
        from dotnet_platform import scope
        root = project(self)
        portions = {platform: scope(root, native_join(), FACTS, platform, selection())
                    for platform in ('linux', 'windows')}
        for platform, line in (('windows', '4'), ('linux', '5')):
            with self.subTest(platform):
                [module] = portions[platform][0]
                self.assertEqual([line], list(module['lines']))
                self.assertEqual([f'{SOURCE_PATH}:{line}:0:0:1:0'], list(module['branches']))
                self.assertEqual([int(line)], [method['line'] for method in module['methods']])
        owners = portions['linux'][1]['denominators'][SOURCE_PATH]
        self.assertEqual({'4': 'windows', '5': 'linux'}, owners['lines'])
        self.assertEqual({f'{SOURCE_PATH}:4:0:0:1:0': 'windows', f'{SOURCE_PATH}:5:0:0:1:0': 'linux'},
                         owners['branches'])
        self.assertEqual({'Demo/Native::Run|()': 'windows', 'Demo/Native::Plain|()': 'linux'}, owners['methods'])

    def test_the_receipt_pins_the_source_and_the_selection(self):
        """Job: contract: coverage-tools-platforms.md, the receipt holds each source's LF-normalized SHA-256 and a
        selection hash that changes with the selection"""
        from dotnet_platform import scope
        root = project(self)
        first = scope(root, native_join(), FACTS, 'linux', selection())[1]
        again = scope(root, native_join(), FACTS, 'linux', selection())[1]
        other = scope(root, native_join(), FACTS, 'linux',
                      selection(windows_tests={'reason': 'another reason', 'tests': [TEST]}))[1]
        self.assertEqual({SOURCE_PATH: lf_sha256(SOURCE)}, first['sources'])
        self.assertEqual(first['selection_sha256'], again['selection_sha256'])
        self.assertNotEqual(first['selection_sha256'], other['selection_sha256'])

    def test_a_named_member_the_compiled_sources_lack_fails_when_the_join_is_scoped(self):
        """Job: contract: coverage-tools-platforms.md, a named member missing from the compiled source inventory,
        or a selected source outside it, fails when the join is scoped"""
        from dotnet_platform import scope
        root = project(self)
        write(root / 'Services/Other.cs', 'class Other { void Wait() { } }\n')
        beside = selection(native={**selection()['native'], 'Services/Other.cs': {
            'sha256': lf_sha256('class Other { void Wait() { } }\n'), 'windows': ['Wait']}})
        cases = {'member missing': (FACTS, selection(native={SOURCE_PATH: {'sha256': lf_sha256(SOURCE),
                                                                           'windows': ['Run', 'Stop']}})),
                 'source outside the inventory': (FACTS, beside)}
        for name, (facts, value) in cases.items():
            with self.subTest(name), self.assertRaises(ValueError):
                scope(root, native_join(), facts, 'linux', value)


class SelectedRunTests(unittest.TestCase):
    """CI's Windows leg runs only the selected tests: each must run and pass, and nothing else may run."""

    def evidence(self, summary, *rows):
        folder = Scratch(self).folder('evidence')
        (folder / 'altcover-runner.stdout').write_text(
            f'Test run for DynaDocs.Tests.dll (.NETCoreApp,Version=v10.0)\n{summary}\n', encoding='utf-8')
        (folder / 'windows-tests.trx').write_bytes(_trx(*rows))
        return folder

    def test_a_selected_run_where_every_selected_test_passed_counts_them(self):
        """Job: contract: coverage-tools-platforms.md, on Windows the receipt counts the selected suite's passes"""
        from dotnet_platform import selected_tests
        value = selection(windows_tests={'reason': 'why', 'tests': [TEST, OTHER]})
        evidence = self.evidence('Passed!  - Failed:     0, Passed:     2, Skipped:     0, Total:     2, '
                                 'Duration: 3 s', (TEST, 'Passed'), (OTHER, 'Passed'))
        counts = selected_tests(evidence, value)
        self.assertEqual((2, 2), (counts['passed'], counts['total']))

    def test_a_skipped_failed_or_missing_selected_test_fails_the_windows_run(self):
        """Job: contract: coverage-tools-platforms.md, a skipped selected test fails the Windows run, and so does
        one that failed or never ran: the suite's verdict, not a measurement defect"""
        from dotnet_platform import selected_tests
        from gate_policy import SelectedTestsFailed
        value = selection(windows_tests={'reason': 'why', 'tests': [TEST, OTHER]})
        cases = {'skipped in the summary': ('Passed!  - Failed: 0, Passed: 1, Skipped: 1, Total: 2',
                                            [(TEST, 'Passed'), (OTHER, 'NotExecuted')]),
                 'a skip only the summary counts': ('Passed!  - Failed: 0, Passed: 2, Skipped: 1, Total: 3',
                                                    [(TEST, 'Passed'), (OTHER, 'Passed')]),
                 'skipped in the results': ('Passed!  - Failed: 0, Passed: 2, Skipped: 0, Total: 2',
                                            [(TEST, 'Passed'), (OTHER, 'NotExecuted')]),
                 'failed': ('Failed!  - Failed: 1, Passed: 1, Skipped: 0, Total: 2',
                            [(TEST, 'Passed'), (OTHER, 'Failed')]),
                 'never ran': ('Passed!  - Failed: 0, Passed: 1, Skipped: 0, Total: 1', [(TEST, 'Passed')])}
        for name, (summary, rows) in cases.items():
            with self.subTest(name), self.assertRaises(SelectedTestsFailed):
                selected_tests(self.evidence(summary, *rows), value)

    def test_an_unselected_test_in_a_selected_run_is_refused(self):
        """Job: contract: coverage-tools-platforms.md, Windows runs only the selected tests; a run holding any
        other test, or whose summary counts other cases than its results, is refused"""
        from dotnet_platform import selected_tests
        cases = {'unselected test ran': ('Passed!  - Failed: 0, Passed: 2, Skipped: 0, Total: 2',
                                         [(TEST, 'Passed'), ('DynaDocs.Tests.Demo.PlainTests.Plain', 'Passed')]),
                 'summary disagrees': ('Passed!  - Failed: 0, Passed: 3, Skipped: 0, Total: 3', [(TEST, 'Passed')])}
        for name, (summary, rows) in cases.items():
            with self.subTest(name), self.assertRaises(ValueError):
                selected_tests(self.evidence(summary, *rows), selection())


class ReleaseValidationTests(unittest.TestCase):
    """Release validation runs the whole suite once and reads its TRX for the declared Windows cases."""

    def test_a_whole_suite_run_where_every_declared_case_passed_is_accepted(self):
        """Job: contract: DYD-1738, the whole-suite TRX proves each declared Windows case ran and passed,
        whatever the suite's other tests did"""
        from dotnet_platform import declared_passed
        trx = _trx((TEST, 'Passed'), ('DynaDocs.Tests.Other.LinuxOnly', 'NotExecuted'),
                   (OTHER, 'Passed'), (OTHER, 'Passed'), ('DynaDocs.Tests.Other.Plain', 'Failed'))
        self.assertEqual(sorted([TEST, OTHER, OTHER]), sorted(declared_passed(trx, [TEST, OTHER])))

    def test_a_declared_case_that_skipped_failed_a_row_or_never_ran_fails_the_check(self):
        """Job: contract: DYD-1738, every result row of each declared case must pass, and each must have run"""
        from dotnet_platform import declared_passed
        from gate_policy import SelectedTestsFailed
        cases = {'skipped': [(TEST, 'Passed'), (OTHER, 'NotExecuted')],
                 'one theory row failed': [(TEST, 'Passed'), (OTHER, 'Passed'), (OTHER, 'Failed')],
                 'never ran': [(TEST, 'Passed'), ('DynaDocs.Tests.Other.Plain', 'Passed')]}
        for name, rows in cases.items():
            with self.subTest(name), self.assertRaises(SelectedTestsFailed):
                declared_passed(_trx(*rows), [TEST, OTHER])


if __name__ == '__main__':
    unittest.main()
