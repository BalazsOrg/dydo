"""What the join accounts for instead of counting, and what it cannot account for
(coverage-tools-measurement.md "OpenCover and MethodDef token schema" and "Portable-PDB document origins").

Coverage is read from the made-up report by `coverage_methods` with the structural tokens excluded, as the
campaign reads it, then joined."""
import unittest

from csharp_join_fixtures import M, N, SIGNATURES, Project, report
from test_csharp_join_ownership import Join, authored, behavior, point


class AccountingTests(unittest.TestCase):
    def test_a_records_synthesized_getter_and_copy_constructor_are_audited_and_not_counted(self):
        """Job: contract: coverage-tools-measurement.md, a SourceBehavior structural member, here a record's
        synthesized auto getter and copy constructor, is not eligible, so the campaign reads its report without
        them, and the join accounts for each with its evidence instead of counting it"""
        from csharp_join import coverage_methods, excluded_physical_tokens, join_methods
        project = Project(self)
        record = project.root / 'src/R.cs'
        record.write_text('record R { public int Auto { get; set; } }', encoding='utf-8')
        project.urls['src/R.cs'] = str(record)
        join = Join(project)
        join.source['files'].append({'path': 'src/R.cs', 'methods': []})
        join.source['behavior'] = behavior(structural_methods=[
            {'key': 'R::get_Auto()', 'reason': 'semantic synthesized auto accessor'},
            {'key': 'R::.ctor(R)', 'reason': 'semantic synthesized record copy constructor'}])
        evidence = [point(project, 'src/R.cs', 1, 11, 41)]
        methods = [*join.assembly()['methods'],
                   {'token': 201, 'identity': 'System.Int32 R::get_Auto()', 'key': 'R::get_Auto()', 'points': evidence},
                   {'token': 202, 'identity': 'System.Void R::.ctor(R)', 'key': 'R::.ctor(R)', 'points': evidence}]
        excluded = excluded_physical_tokens(join.source, {'methods': methods})
        self.assertEqual({201, 202}, excluded)
        # AltCover's report holds no visits for either synthesized member.
        coverage = coverage_methods(report(project), project.root, {**project.assembly(), 'methods': methods},
                                    ['bin/A.dll'], excluded)
        joined = join_methods(project.root, join.source, {'assembly_name': 'A', 'methods': methods}, coverage)
        audits = {row['token']: row for row in joined['accounting'] if row.get('token') in (201, 202)}
        self.assertEqual({201: 'semantic synthesized auto accessor', 202: 'semantic synthesized record copy constructor'},
                         {token: row['sourceBehavior']['reason'] for token, row in audits.items()})
        self.assertEqual({'src/R.cs'}, {item['path'] for row in audits.values() for item in row['evidence']})
        modules = {module['path']: module for module in joined['modules']}
        self.assertEqual(({'3': 2, '4': 0}, {}), (modules['src/A.cs']['lines'], modules['src/R.cs']['lines']))
        self.assertEqual(2, joined['accountingSummary']['total'])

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
