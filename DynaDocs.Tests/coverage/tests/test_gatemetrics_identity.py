"""The source behaviour facts the join matches to emitted methods, from the built GateMetrics producer
(coverage-tools-measurement.md "OpenCover and MethodDef token schema": SourceBehavior structural members,
and the C# campaign's identity facts).

Every row here ports a trap of the old `test_csharp_metrics.py`. Each one is a shape whose semantic key must
equal its emitted key, or whose behaviour must be owned once, for the join to match it."""
import unittest

from gatemetrics_fixtures import compiled, linux_only


def setUpModule():
    linux_only()


def emitted_keys():
    return {row['key'] for row in compiled()['emitted']['methods']}


class ConstructorTests(unittest.TestCase):
    def test_field_initializers_are_owned_once_by_each_constructor_that_runs_them(self):
        """Job: trap: the old test_csharp_metrics.py row, a partial class's field initializers are distinct
        fragments shared by its two non-delegating constructors; the constructor that delegates with this(...)
        runs none, and every constructor's key is an emitted key"""
        behavior = compiled()['source']['behavior']
        flag, value, delegating = ('Shared::.ctor`0(System.Boolean)', 'Shared::.ctor`0(System.Int32)',
                                   'Shared::.ctor`0()')
        fields = [row for row in behavior['fragments'] if row['kind'] == 'initializer' and row['path'].startswith('Partial')]
        self.assertEqual(['PartialA.cs', 'PartialB.cs'], sorted(row['path'] for row in fields))
        self.assertEqual(2, len({row['id'] for row in fields}))
        for row in fields:
            with self.subTest(row['path']):
                self.assertEqual([flag, value], sorted(row['owners']))
        constructors = {row['key']: row for row in behavior['constructors'] if row['key'].startswith('Shared::')}
        # Each scores its own body plus the two initializers it runs; the delegating one runs neither.
        self.assertEqual({flag: 3, value: 2, delegating: 0},
                         {key: row['cognitive'] for key, row in constructors.items()})
        initializers = {row['id'] for row in fields}
        self.assertEqual({flag: initializers, value: initializers, delegating: set()},
                         {key: initializers & set(row['fragments']) for key, row in constructors.items()})
        self.assertTrue(set(constructors) <= emitted_keys())

    def test_a_records_base_arguments_are_a_constructor_clause(self):
        """Job: trap: the old test_csharp_metrics.py row, a primary record's base arguments are a constructor
        clause fragment, counted with its initializer in the one record constructor"""
        behavior = compiled()['source']['behavior']
        [record] = [row for row in behavior['constructors'] if row['key'].startswith('Derived::')]
        self.assertEqual(2, record['cognitive'])
        self.assertTrue(any(row['kind'] == 'constructor-clause' and row['path'] == 'Records.cs'
                            for row in behavior['fragments']))

    def test_an_auto_property_accessor_is_structural_and_an_explicit_one_is_not(self):
        """Job: trap: the old test_csharp_metrics.py row, an auto-property's synthesized accessor is a structural
        member and an authored accessor is not"""
        structural = {row['key'] for row in compiled()['source']['behavior']['structural_methods']}
        self.assertTrue(any('Shared::get_Auto' in key for key in structural))
        self.assertFalse(any('get_Explicit' in key for key in structural))


class KeyTests(unittest.TestCase):
    def test_every_declared_member_key_is_an_emitted_key(self):
        """Job: trap: the old test_csharp_metrics.py rows, nested generic metadata, dynamic parameters and
        conversion operators that differ only by return type each keep one semantic key equal to the emitted one"""
        declared = [row['key'] for row in compiled()['source']['behavior']['declared_methods']]
        self.assertEqual(len(declared), len(set(declared)))
        self.assertTrue(set(declared) <= emitted_keys())
        self.assertIn('Outer`1/Inner`1::M`1(!0&,!1[,],!!0)', declared)
        self.assertIn('Dyn::Echo`0(System.Object)', declared)
        operators = sorted(key for key in declared if key.startswith('Conv::op_'))
        self.assertEqual(['System.Int32', 'System.Int64', 'System.String'],
                         sorted(key.rsplit('->', 1)[1] for key in operators))
        self.assertEqual(sorted(key for key in emitted_keys() if key.startswith('Conv::op_')), operators)

    def test_an_async_method_names_its_kickoff_and_side_by_side_lambdas_keep_their_own_points(self):
        """Job: trap: the old test_csharp_metrics.py row, an async method's state machine names its kickoff, and
        two lambdas declared side by side keep distinct points"""
        methods = compiled()['emitted']['methods']
        self.assertEqual(['System.Threading.Tasks.Task`1<System.Int32> Later::A()'],
                         [row['kickoff'] for row in methods if row['kickoff']])
        lambdas = [row['points'] for row in methods if 'Later' in row['identity'] and 'b__' in row['identity']
                   and row['points']]
        self.assertEqual(2, len(lambdas))
        self.assertNotEqual(lambdas[0], lambdas[1])


if __name__ == '__main__':
    unittest.main()
