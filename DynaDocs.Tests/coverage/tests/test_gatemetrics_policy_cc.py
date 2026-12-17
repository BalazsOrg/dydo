"""Roslyn policy CC and cognitive complexity, from the built GateMetrics producer's `--syntax` mode
(coverage-tools-measurement.md "Roslyn policy CC").

Expected values come from the spec: policy CC is 1 plus one per listed node kind, never entering a nested
callable; cognitive complexity is SonarAnalyzer's metric, so its values follow Sonar's published rules."""
import unittest

from gatemetrics_fixtures import PRODUCER_ROWS, measure, run

# One method per node kind the spec lists, each holding exactly one such node.
KINDS = {
    'If': 'int If(bool a) { if (a) return 1; return 0; }',
    'Conditional': 'int Conditional(bool a) => a ? 1 : 0;',
    'For': 'void For() { for (int i = 0; i < 1; i++) { } }',
    'Foreach': 'void Foreach(int[] xs) { foreach (var x in xs) { } }',
    'ForeachVariable': 'void ForeachVariable((int, int)[] xs) { foreach (var (p, q) in xs) { } }',
    'While': 'void While(bool a) { while (a) { } }',
    'Do': 'void Do(bool a) { do { } while (a); }',
    'Case': 'void Case(int n) { switch (n) { case 1: break; } }',
    'Default': 'void Default(int n) { switch (n) { default: break; } }',
    'Arm': 'int Arm(int n) => n switch { _ => 1 };',
    'And': 'bool And(bool a, bool b) => a && b;',
    'Or': 'bool Or(bool a, bool b) => a || b;',
    'Coalesce': 'object Coalesce(object a) => a ?? 1;',
    'CoalesceAssign': 'void CoalesceAssign(object a) { a ??= 1; }',
    'Access': 'int? Access(string s) => s?.Length;',
    'AndPattern': 'bool AndPattern(int n) => n is > 0 and < 5;',
    'OrPattern': 'bool OrPattern(int n) => n is 1 or 2;',
}


def by_member(rows):
    return {row['member']: row for row in rows}


@PRODUCER_ROWS
class PolicyCcTests(unittest.TestCase):
    def test_each_listed_node_kind_adds_one(self):
        """Job: contract: coverage-tools-measurement.md, policy CC is 1 plus the number of if, conditional,
        for, foreach, foreach-variable, while, do, case label, default label, switch-expression arm, &&, ||, ??,
        ??=, conditional access, and and/or pattern nodes; a method with none is 1"""
        rows = by_member(measure('class K { int Straight() => 1; ' + ' '.join(KINDS.values()) + ' }'))
        self.assertEqual(1, rows['Straight']['policy_cc'])
        for name in KINDS:
            with self.subTest(name):
                self.assertEqual(2, rows[name]['policy_cc'])

    def test_a_construct_the_list_omits_adds_nothing(self):
        """Job: contract: coverage-tools-measurement.md, only the listed kinds count: a try with a catch clause, its
        when filter and a finally adds nothing, while a && inside the filter still adds one"""
        rows = by_member(measure('class T { int Plain() { try { return 1; } catch when (System.Environment.TickCount > 0) '
                                 '{ return 2; } finally { } } int Filtered(bool a, bool b) { try { return 1; } '
                                 'catch when (a && b) { return 2; } } }'))
        self.assertEqual({'Plain': 1, 'Filtered': 2}, {name: row['policy_cc'] for name, row in rows.items()})

    def test_a_nested_callable_is_measured_on_its_own_control_flow(self):
        """Job: contract: coverage-tools-measurement.md, the count never enters a nested callable: local functions
        and lambdas are each measured on their own, and their decisions are not the method's"""
        rows = measure('class A { int M(int x) { int L(int y) { if (y > 0) return 1; return 0; } '
                       'System.Func<int, int> f = z => z > 0 ? 1 : 0; return L(x) + f(x); } }')
        self.assertEqual(3, len({row['id'] for row in rows}))
        self.assertEqual({'M': 1, 'L': 2, '<lambda>': 2}, {row['member']: row['policy_cc'] for row in rows})

    def test_a_nested_callable_has_its_own_identity_and_sonar_cognitive_complexity(self):
        """Job: trap: the old test_csharp_metrics.py row, a local function and a lambda are their own rows with
        their own identities, and each carries Sonar's cognitive complexity of its own declaration. Sonar counts
        a nested function as a nesting level, so one if, or one conditional, inside it scores 1 plus 1 for that
        nesting"""
        rows = measure('class A { int M(int x) { int L(int y) { if (y > 0) return 1; return 0; } '
                       'System.Func<int, int> f = z => z > 0 ? 1 : 0; return L(x) + f(x); } }')
        nested = {row['member']: row for row in rows if row['member'] != 'M'}
        self.assertEqual({'L': 2, '<lambda>': 2}, {name: row['cognitive'] for name, row in nested.items()})
        self.assertEqual(2, len({row['id'] for row in nested.values()}))

    def test_accessors_and_expression_bodied_members_are_each_measured(self):
        """Job: contract: coverage-tools-measurement.md, accessors and expression-bodied members are each measured
        on their own control flow"""
        rows = measure('class P { bool f; int Body { get { if (f) return 1; return 0; } } '
                       'int Expression => f ? 1 : 0; int this[int i] => i > 0 ? 1 : 0; }')
        self.assertEqual([('GetAccessorDeclaration', 2), ('PropertyDeclaration', 2), ('IndexerDeclaration', 2)],
                         [(row['kind'], row['policy_cc']) for row in rows])

    def test_top_level_statements_are_one_synthetic_main_member(self):
        """Job: contract: coverage-tools-measurement.md, a top-level-statements file is measured as one synthetic
        Program::<Main>$ member"""
        [row] = measure('if (args.Length > 0) System.Console.WriteLine(args[0]);')
        self.assertEqual(('Program', '<Main>$', 2, 1), (row['type'], row['member'], row['policy_cc'], row['cognitive']))
        [row] = measure('int total = 0;\nforeach (var a in args) total++;\nif (total > 1) System.Console.WriteLine(total);\n')
        self.assertEqual(('<Main>$', 1, 3, 3, 2),
                         (row['member'], row['line'], row['end_line'], row['policy_cc'], row['cognitive']))


@PRODUCER_ROWS
class CognitiveTests(unittest.TestCase):
    def test_cognitive_complexity_is_sonars_metric(self):
        """Job: trap: the old test_csharp_metrics.py rows, cognitive complexity follows SonarAnalyzer's rules for
        recursion, switch expressions, boolean runs and nesting, not policy CC"""
        rows = by_member(measure('class A { int R(int x) { if (x == 0) return 0; return R(x - 1); } '
                                 'int S(int x) => x switch { 1 => 1, 2 => 2, _ => 0 }; '
                                 'bool B(bool a, bool b, bool c) { if (a && b && c) return true; return false; } '
                                 'void N(bool a, bool b) { if (a) { if (b) { } } } }'))
        self.assertEqual({'R': 2, 'S': 1, 'B': 2, 'N': 3}, {name: row['cognitive'] for name, row in rows.items()})
        self.assertEqual(4, rows['S']['policy_cc'])


@PRODUCER_ROWS
class SyntaxModeTests(unittest.TestCase):
    def test_overloads_and_same_short_types_keep_distinct_identities_and_counts(self):
        """Job: trap: the old test_csharp_metrics.py row, overloads and same-named types in two namespaces keep
        distinct identities, their parameter counts and the constructor flag"""
        rows = measure('namespace One { class A { void M(int x) { } void M(string x) { } } } '
                       'namespace Two { class A { void M(int x) { } A(int a, int b, int c, int d, int e, int f, int g, int h) { } } }')
        self.assertEqual(4, len({row['id'] for row in rows}))
        self.assertEqual([(1, False), (1, False), (1, False), (8, True)],
                         [(row['parameters'], row['constructor']) for row in rows])

    def test_malformed_source_fails_without_partial_facts(self):
        """Job: trap: the old test_csharp_metrics.py row, malformed source exits 2 and emits no facts"""
        result = run('--syntax', stdin='class {')
        self.assertEqual((2, ''), (result.returncode, result.stdout.strip()))

    def test_an_unknown_mode_exits_2_without_facts(self):
        """Job: trap: the old test_csharp_metrics.py row, a mode the producer does not offer exits 2 and emits
        nothing, before it reads its arguments"""
        result = run('--shadow', 'subject.dll', '--root', '.')
        self.assertEqual((2, ''), (result.returncode, result.stdout.strip()))


if __name__ == '__main__':
    unittest.main()
