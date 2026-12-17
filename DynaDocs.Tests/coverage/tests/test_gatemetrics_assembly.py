"""The assembly identity facts the C# campaign compares, checked against the compiled fixture itself
(coverage-tools-measurement.md "The C# campaign": MVID, MethodDef tokens, signatures and points).

The expected MVID and MethodDef rows come from `pe_metadata`, a reader of the assembly's own metadata that
shares nothing with the producer's Cecil. Expected signatures come from the C# sources, and expected point
columns from the source text."""
import unittest

import pe_metadata
from gatemetrics_fixtures import compiled, linux_only, run
from gatemetrics_sources import SOURCES


def setUpModule():
    linux_only()


def methods_by_identity():
    return {row['identity']: row for row in compiled()['emitted']['methods']}


def span(path, text, length):
    """The zero-based (line, column, end line, end column) of `text` in a one-line fixture source."""
    column = SOURCES[path].index(text)
    return (1, column, 1, column + length)


class IdentityTests(unittest.TestCase):
    def test_the_module_mvid_and_every_methoddef_token_are_the_assemblys_own(self):
        """Job: contract: coverage-tools-measurement.md "The C# campaign", the identity the campaign compares
        holds the module MVID and each method's MethodDef token, as the assembly's metadata records them"""
        facts = compiled()
        mvid, names = pe_metadata.read(facts['assembly'])
        emitted = facts['emitted']
        self.assertEqual(mvid, emitted['module_id'])
        self.assertEqual(sorted(names), sorted(row['token'] for row in emitted['methods']))
        for row in emitted['methods']:
            with self.subTest(row['identity']):
                self.assertEqual(names[row['token']], row['identity'].split('::', 1)[1].split('(', 1)[0])

    def test_each_emitted_signature_is_the_sources_own(self):
        """Job: contract: coverage-tools-measurement.md, each method's identity is its original emitted signature:
        return type, declaring type, name and parameter types as the source declares them"""
        expected = {'System.Int32 Later::L()', 'System.Object Dyn::Echo(System.Object)',
                    'System.Int32 Conv::op_Explicit(Conv)', 'System.Int64 Conv::op_Explicit(Conv)',
                    'System.String Conv::op_Implicit(Conv)', 'System.Void Shared::.ctor(System.Boolean)',
                    'System.Void Shared::.ctor(System.Int32)', 'System.Int32 Named::Value()'}
        self.assertTrue(expected <= set(methods_by_identity()), expected - set(methods_by_identity()))

    def test_points_carry_the_sources_own_spans(self):
        """Job: contract: coverage-tools-measurement.md, the points are the PDB's, in one-based lines and
        zero-based columns: an expression body and two lambdas declared side by side each cover their own text"""
        by_identity = methods_by_identity()
        cases = {'System.Int32 Named::Value()': span('objective/Named.g.cs', '1;', 1),
                 'System.Int32 Later/<>c::<L>b__2_0()': span('Async.cs', '1, b', 1),
                 'System.Int32 Later/<>c::<L>b__2_1()': span('Async.cs', '2; return', 1)}
        for identity, expected in cases.items():
            with self.subTest(identity):
                self.assertEqual([expected], [(point['line'], point['column'], point['end_line'], point['end_column'])
                                              for point in by_identity[identity]['points']])


class InvocationTests(unittest.TestCase):
    def test_the_retired_invocations_exit_2_against_a_real_assembly(self):
        """Job: trap: the old test_csharp_metrics.py rows, the legacy `--assembly` without its project and the
        shadow mode with its output, each given a real assembly and PDB, exit 2 and emit nothing"""
        facts = compiled()
        cases = {'legacy assembly mode': ('--assembly', facts['assembly'], '--root', facts['root']),
                 'shadow mode': ('--shadow', facts['assembly'], '--root', facts['root'], '--output', 'derived')}
        for name, args in cases.items():
            with self.subTest(name):
                result = run(*args)
                self.assertEqual((2, ''), (result.returncode, result.stdout.strip()))


if __name__ == '__main__':
    unittest.main()
