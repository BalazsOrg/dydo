"""The declared Windows .NET cases, read from a test run's TRX results.

Release validation runs the whole suite once; `declared_passed` reads that run's TRX and requires
each declared Windows case to have run and passed. CI's selected run keeps `_ran`, which also refuses
any test the selection did not declare."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from dotnet_platform import _ran, declared_passed

_NAMESPACE = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'
_DECLARED = ['DynaDocs.Tests.Guard.WindowsTests.Owns_job', 'DynaDocs.Tests.Guard.WindowsTests.Paths']


def _trx(*rows):
    """A TRX holding each (method, outcome) row; rows of one method share its definition, like a theory."""
    ids = {method: f'id-{index}' for index, method in enumerate(dict.fromkeys(method for method, _ in rows))}
    definitions = ''.join(
        f'<UnitTest name="{method}" id="{test_id}"><TestMethod className="{method.rsplit(".", 1)[0]}"'
        f' name="{method.rsplit(".", 1)[1]}" /></UnitTest>' for method, test_id in ids.items())
    results = ''.join(f'<UnitTestResult testId="{ids[method]}" testName="{method}" outcome="{outcome}" />'
                      for method, outcome in rows)
    return (f'<TestRun xmlns="{_NAMESPACE}"><TestDefinitions>{definitions}</TestDefinitions>'
            f'<Results>{results}</Results></TestRun>').encode('utf-8')


class DeclaredPassedTests(unittest.TestCase):
    def test_a_whole_suite_run_where_every_declared_case_passed_is_accepted(self):
        """Job: contract: DYD-1738, release validation's whole-suite TRX proves each declared Windows
        case ran and passed, whatever the suite's other tests did"""
        trx = _trx((_DECLARED[0], 'Passed'), ('DynaDocs.Tests.Other.Linux_only', 'NotExecuted'),
                   (_DECLARED[1], 'Passed'), (_DECLARED[1], 'Passed'), ('DynaDocs.Tests.Other.Plain', 'Passed'))

        self.assertEqual([_DECLARED[0], _DECLARED[1], _DECLARED[1]], declared_passed(trx, _DECLARED))

    def test_a_skipped_declared_case_fails_the_check(self):
        """Job: contract: DYD-1738, a declared Windows case that skipped leaves no proof and fails"""
        trx = _trx((_DECLARED[0], 'Passed'), (_DECLARED[1], 'NotExecuted'))

        with self.assertRaisesRegex(ValueError, 'did not pass: .*Paths is NotExecuted'):
            declared_passed(trx, _DECLARED)

    def test_a_failed_theory_row_of_a_declared_case_fails_the_check(self):
        """Job: contract: DYD-1738, every result row of a declared case must pass"""
        trx = _trx((_DECLARED[0], 'Passed'), (_DECLARED[1], 'Passed'), (_DECLARED[1], 'Failed'))

        with self.assertRaisesRegex(ValueError, 'did not pass: .*Paths is Failed'):
            declared_passed(trx, _DECLARED)

    def test_a_declared_case_with_no_result_fails_the_check(self):
        """Job: contract: DYD-1738, a declared Windows case missing from the run fails by its name"""
        trx = _trx((_DECLARED[0], 'Passed'), ('DynaDocs.Tests.Other.Plain', 'Passed'))

        with self.assertRaisesRegex(ValueError, 'did not run: DynaDocs.Tests.Guard.WindowsTests.Paths'):
            declared_passed(trx, _DECLARED)


class SelectedRunTests(unittest.TestCase):
    def test_a_selected_run_still_refuses_an_undeclared_test(self):
        """Job: contract: CI's selected Windows .NET run, nothing the selection did not declare may run"""
        trx = _trx((_DECLARED[0], 'Passed'), (_DECLARED[1], 'Passed'), ('DynaDocs.Tests.Other.Plain', 'Passed'))

        with self.assertRaisesRegex(ValueError, 'Undeclared Windows test ran: DynaDocs.Tests.Other.Plain'):
            _ran(trx, _DECLARED)

    def test_a_selected_run_still_refuses_a_skipped_declared_test(self):
        """Job: contract: CI's selected Windows .NET run, a skip is missing proof"""
        trx = _trx((_DECLARED[0], 'Passed'), (_DECLARED[1], 'NotExecuted'))

        with self.assertRaisesRegex(ValueError, 'did not pass: .*Paths is NotExecuted'):
            _ran(trx, _DECLARED)


if __name__ == '__main__':
    unittest.main()
