"""What the join accounts for instead of counting, and what it cannot account for
(coverage-tools-measurement.md "OpenCover and MethodDef token schema" and "Portable-PDB document origins").

Coverage is read from the made-up report by `coverage_methods` with the structural tokens excluded, as the
campaign reads it, then joined."""
import unittest

from csharp_join_fixtures import M, N, SIGNATURES, Project, standard_methods
from test_csharp_join_ownership import Join, authored, behavior, point


class AccountingTests(unittest.TestCase):
    def test_a_structural_member_the_report_omits_is_audited_with_its_evidence_and_not_counted(self):
        """Job: contract: coverage-tools-measurement.md, a SourceBehavior structural member is not eligible, so the
        campaign reads its report without it, and the join accounts for it with its evidence instead of counting it"""
        from csharp_join import excluded_physical_tokens
        join = Join(Project(self))
        join.source['behavior'] = behavior(structural_methods=[{'key': 'A::N()', 'reason': 'synthesized accessor'}])
        join.source['files'][0]['methods'] = join.source['files'][0]['methods'][:1]  # nothing authored N
        methods = standard_methods()
        del methods[N]  # AltCover reports no visits for it
        coverage = join.read(methods, excluded_physical_tokens(join.source, join.assembly()))
        joined = join.run(coverage)
        [audit] = [row for row in joined['accounting'] if row.get('token') == N]
        self.assertEqual('synthesized accessor', audit['sourceBehavior']['reason'])
        self.assertEqual([4], [row['line'] for row in audit['evidence']])
        self.assertEqual({'3': 2}, joined['modules'][0]['lines'])
        self.assertEqual(1, joined['accountingSummary']['total'])

    def test_a_generated_member_without_source_behavior_is_never_excused(self):
        """Job: trap: the old test_csharp_join.py row, a getter or constructor the compiler generated, with no
        SourceBehavior classification, is never excluded by its name or its generated flag"""
        from csharp_join import join_methods
        project = Project(self)
        (project.root / 'src/Auto.cs').write_text('class A { int Auto { get => 1; } }', encoding='utf-8')
        source = {'files': [{'path': 'src/Auto.cs', 'methods': []}], 'generated_files': [], 'behavior': behavior()}
        for key, identity in (('A::get_Auto()', 'System.Int32 A::get_Auto()'), ('A::.ctor()', 'System.Void A::.ctor()')):
            physical = {'token': 1, 'identity': identity, 'key': key, 'generated': True,
                        'points': [point(project, 'src/Auto.cs', 1, 0, 36)]}
            with self.subTest(key), self.assertRaises(ValueError):
                join_methods(project.root, source, {'assembly_name': 'A', 'methods': [physical]}, {})

    def test_a_method_with_no_visible_point_is_accounted_without_an_origin(self):
        """Job: trap: the old test_csharp_join.py row, a method with no non-hidden portable-PDB point is accounted
        for, never excluded by origin and never counted"""
        from csharp_join import join_methods
        join = Join(Project(self))
        assembly = join.assembly()
        assembly['methods'].append({'token': 99, 'identity': 'System.Void A::Hidden()', 'key': 'A::Hidden()',
                                    'points': []})
        joined = join_methods(join.project.root, join.source, assembly, join.read())
        [row] = [row for row in joined['accounting'] if row.get('identity') == 'System.Void A::Hidden()']
        self.assertNotIn('origins', row)
        self.assertEqual({'3': 2, '4': 0}, joined['modules'][0]['lines'])

    def test_a_join_that_cannot_account_for_every_point_stops(self):
        """Job: trap: the old test_csharp_join.py rows, a named member without coverage, a PDB point the coverage
        lacks, and an authored method no emitted body maps to each stop the join"""
        join = Join(Project(self))
        with self.subTest('no coverage for a named member'), self.assertRaises(ValueError):
            join.run({SIGNATURES[M]: {'files': {'src/A.cs': {'Lines': {'3': 1}, 'Branches': []}}}})
        with self.subTest('a PDB point the coverage lacks'), self.assertRaises(ValueError):
            join.run({SIGNATURES[M]: {'files': {'src/A.cs': {'Lines': {'3': 1}, 'Branches': []}}},
                      SIGNATURES[N]: {'files': {'src/A.cs': {'Lines': {'5': 1}, 'Branches': []}}}})
        join.source['files'][0]['methods'].append(authored('A.Unemitted', 5, 0, 1))
        with self.subTest('an authored method nothing emitted'), self.assertRaises(ValueError):
            join.run()


if __name__ == '__main__':
    unittest.main()
