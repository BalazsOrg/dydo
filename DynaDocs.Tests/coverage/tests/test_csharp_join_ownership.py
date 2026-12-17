"""Joining the read report to the authored source: which points count, and which member owns each
(coverage-tools-measurement.md "Portable-PDB document origins", testing-measurements.md .NET platform coverage).

The report is read from a made-up OpenCover session by `coverage_methods`, as the campaign reads it, and
joined with portable-PDB points that carry spans and checksums."""
import hashlib
import unittest

from csharp_join_fixtures import G, M, N, P, SIGNATURES, Project, report


def point(project, path, line, column, end_column, algorithm='SHA256', offset=0):
    """A maintained portable-PDB point with the checksum of the document's current bytes."""
    raw = (project.root / path).read_bytes()
    return {'path': path, 'origin': 'maintained', 'checksum_algorithm': algorithm,
            'checksum': hashlib.new(algorithm.lower().replace('-', ''), raw).hexdigest(),
            'line': line, 'column': column, 'end_line': line, 'end_column': end_column, 'offset': offset}


def authored(identity, line, column, end_column, constructor=False):
    return {'id': identity, 'line': line, 'column': column, 'end_line': line, 'end_column': end_column,
            'constructor': constructor, 'cognitive': 0, 'policy_cc': 1, 'parameters': 0}


def behavior(**rows):
    return {'constructors': [], 'fragments': [], 'structural_methods': [], 'declared_methods': [], **rows}


class Join:
    """The facts for one join of the fixture project: src/A.cs's M and N, plus generated G and package P."""

    def __init__(self, project):
        self.project = project
        self.source = {'files': [{'path': 'src/A.cs', 'methods': [authored('A.M', 3, 4, 31), authored('A.N', 4, 4, 16)]}],
                       'generated_files': ['obj/G.cs', 'nuget:p/1.0/build/P.cs'], 'behavior': behavior()}
        self.methods = {M: [point(project, 'src/A.cs', 3, 21, 30)], N: [point(project, 'src/A.cs', 4, 13, 16)],
                        G: [{'path': 'obj/G.cs', 'origin': 'generated', 'line': 1}],
                        P: [{'path': 'nuget:p/1.0/build/P.cs', 'origin': 'package', 'line': 1}]}

    def assembly(self):
        return {'assembly_name': 'A', 'methods': [{'token': token, 'identity': SIGNATURES[token],
                                                   'key': SIGNATURES[token].split(' ', 1)[1], 'points': points}
                                                  for token, points in self.methods.items()]}

    def run(self, coverage=None):
        from csharp_join import coverage_methods, join_methods
        if coverage is None:
            read = {**self.project.assembly(), 'methods': self.assembly()['methods']}
            coverage = coverage_methods(report(self.project), self.project.root, read, ['bin/A.dll'])
        return join_methods(self.project.root, self.source, self.assembly(), coverage)


class OriginTests(unittest.TestCase):
    def test_only_maintained_points_count_and_other_origins_are_excluded_by_origin(self):
        """Job: contract: coverage-tools-measurement.md, only maintained points create a denominator; a method whose
        points are all generated or package is accounted as excluded by origin"""
        joined = Join(Project(self)).run()
        [module] = joined['modules']
        self.assertEqual(('src/A.cs', {'3': 2, '4': 0}), (module['path'], module['lines']))
        self.assertEqual(2, len(module['branches']))
        self.assertEqual([('A.M', 1, 1), ('A.N', 0, 1)],
                         [(row['id'].split('|')[0], row['covered'], row['total']) for row in module['methods']])
        excluded = {row['identity']: row for row in joined['accounting'] if row.get('reason') == 'excluded by origin'}
        self.assertEqual({SIGNATURES[G]: ['generated'], SIGNATURES[P]: ['package']},
                         {identity: row['origins'] for identity, row in excluded.items()})

    def test_a_method_mixing_a_maintained_point_with_another_origin_is_a_measurement_error(self):
        """Job: contract: coverage-tools-measurement.md, a method mixing maintained with another origin is a
        measurement error"""
        join = Join(Project(self))
        join.methods[N] = [*join.methods[N], {'path': 'obj/G.cs', 'origin': 'generated', 'line': 1}]
        with self.assertRaises(ValueError):
            join.run()

    def test_a_maintained_document_must_still_match_its_pdb_checksum(self):
        """Job: contract: coverage-tools-measurement.md, a maintained document whose bytes no longer match the
        PDB's SHA-256 or SHA-1 checksum fails the join; a matching SHA-1 checksum joins"""
        join = Join(Project(self))
        join.methods[N] = [point(join.project, 'src/A.cs', 4, 13, 16, algorithm='SHA1')]
        self.assertEqual({'3': 2, '4': 0}, join.run()['modules'][0]['lines'])
        for algorithm in ('SHA256', 'SHA1'):
            with self.subTest(algorithm):
                join = Join(Project(self))
                join.methods[N] = [{**point(join.project, 'src/A.cs', 4, 13, 16, algorithm=algorithm),
                                    'checksum': hashlib.new(algorithm.lower(), b'older bytes').hexdigest()}]
                with self.assertRaises(ValueError):
                    join.run()


class OwnershipTests(unittest.TestCase):
    def test_each_point_and_branch_goes_to_the_member_whose_emitted_body_owns_it(self):
        """Job: contract: testing-measurements.md .NET platform coverage, a point belongs to the member whose
        emitted body owns it, and a branch to its origin line, so each body records its owner"""
        [module] = Join(Project(self)).run()['modules']
        owners = {row['logical']['id'].split('|')[0]: row for row in module['body_owners']}
        self.assertEqual({'A.M', 'A.N'}, set(owners))
        self.assertEqual(({'3': 2}, 2), (owners['A.M']['lines'], len(owners['A.M']['branches'])))
        self.assertEqual(({'4': 0}, {}), (owners['A.N']['lines'], owners['A.N']['branches']))

    def test_a_field_initializer_goes_with_its_constructor(self):
        """Job: contract: testing-measurements.md .NET platform coverage, a field initializer goes with its
        member: the constructor whose emitted body runs it owns its line"""
        from csharp_join import join_methods
        project = Project(self)
        (project.root / 'src/B.cs').write_text('class B {\n    int x = 1;\n    B() { }\n}\n', encoding='utf-8')
        fragments = [{'id': 'B.x', 'path': 'src/B.cs', 'line': 2, 'column': 8, 'end_line': 2, 'end_column': 13},
                     {'id': 'B..ctor', 'path': 'src/B.cs', 'line': 3, 'column': 4, 'end_line': 3, 'end_column': 11}]
        source = {'files': [{'path': 'src/B.cs', 'methods': [authored('B..ctor', 3, 4, 11, constructor=True)]}],
                  'generated_files': [], 'behavior': behavior(fragments=fragments, constructors=[
                      {'key': 'B::.ctor()', 'cognitive': 0, 'policy_cc': 1, 'parameters': 0,
                       'fragments': ['B.x', 'B..ctor']}])}
        physical = {'token': 1, 'identity': 'System.Void B::.ctor()', 'key': 'B::.ctor()',
                    'points': [point(project, 'src/B.cs', 2, 8, 13), point(project, 'src/B.cs', 3, 8, 11, offset=8)]}
        coverage = {physical['identity']: {'files': {'src/B.cs': {'Lines': {'2': 1, '3': 1}, 'Branches': []}}}}
        joined = join_methods(project.root, source, {'assembly_name': 'B', 'methods': [physical]}, coverage)
        [module] = joined['modules']
        self.assertEqual({'2': 1, '3': 1}, module['lines'])
        self.assertEqual([('B::.ctor()', True)], [(row['id'].split('|')[0], row['constructor']) for row in module['methods']])
        [order] = [row['constructor_order'] for row in joined['accounting'] if 'constructor_order' in row]
        self.assertEqual([['B.x'], ['B..ctor']], [row['fragments'] for row in order])

    def test_a_lambda_owns_its_own_body_and_a_member_that_is_one_lambda_owns_its_emitted_body(self):
        """Job: trap: the old test_csharp_join.py row on `static Func<string, int> Outer(string r) => n => {...}`,
        where the outer member's emitted body lies inside its lambda's span"""
        from csharp_join import join_methods
        project = Project(self)
        (project.root / 'src/A.cs').write_text('\n' * 4, encoding='utf-8')
        outer_key = 'A::Outer`0(System.String)'
        source = {'files': [{'path': 'src/A.cs', 'methods': [
            {**authored('A::Outer', 1, 4, 6), 'end_line': 3}, {**authored('A.Outer::<lambda>', 1, 50, 5), 'end_line': 3}]}],
            'generated_files': [], 'behavior': behavior(declared_methods=[
                {'key': outer_key, 'path': 'src/A.cs', 'line': 1, 'column': 4, 'end_line': 3, 'end_column': 6}])}
        outer = {'token': 1, 'identity': 'System.Func A::Outer(System.String)', 'key': outer_key,
                 'points': [{**point(project, 'src/A.cs', 1, 50, 5), 'end_line': 3}]}
        closure = {'token': 2, 'identity': 'System.Int32 A/<>c__DisplayClass0_0::<Outer>b__0(System.String)',
                   'key': 'A/<>c__DisplayClass0_0::<Outer>b__0`0(System.String)',
                   'points': [point(project, 'src/A.cs', 2, 8, 20)]}
        coverage = {outer['identity']: {'files': {'src/A.cs': {'Lines': {'1': 1}, 'Branches': []}}},
                    closure['identity']: {'files': {'src/A.cs': {'Lines': {'2': 1}, 'Branches': []}}}}
        joined = join_methods(project.root, source, {'assembly_name': 'A', 'methods': [outer, closure]}, coverage)
        self.assertEqual(['A::Outer', 'A.Outer::<lambda>'],
                         [row['id'].split('|')[0] for row in joined['modules'][0]['methods']])

    def test_a_point_on_a_members_end_column_is_outside_it(self):
        """Job: contract: testing-measurements.md .NET platform coverage with positions.py's spans, which end
        exclusively: a point starting where its only candidate member ends has no owner"""
        join = Join(Project(self))
        join.methods[N] = [point(join.project, 'src/A.cs', 4, 16, 17)]
        with self.assertRaises(ValueError):
            join.run({SIGNATURES[M]: {'files': {'src/A.cs': {'Lines': {'3': 1}, 'Branches': []}}},
                      SIGNATURES[N]: {'files': {'src/A.cs': {'Lines': {'4': 1}, 'Branches': []}}}})

    def test_an_owner_the_join_cannot_explain_stops_it(self):
        """Job: trap: the old test_csharp_join.py rows on ownership: a declared member in another file or a
        disjoint span, two equal candidate owners and a duplicate declared member all stop the join"""
        cases = {'declared in another file': [{'key': 'A::N()', 'path': 'src/Other.cs', 'line': 4, 'column': 4,
                                               'end_line': 4, 'end_column': 16}],
                 'declared on a disjoint span': [{'key': 'A::N()', 'path': 'src/A.cs', 'line': 3, 'column': 0,
                                                  'end_line': 3, 'end_column': 2}],
                 'declared twice': [{'key': 'A::N()', 'path': 'src/A.cs', 'line': 4, 'column': 4,
                                     'end_line': 4, 'end_column': 16}] * 2}
        for name, declared in cases.items():
            with self.subTest(name):
                join = Join(Project(self))
                join.source['behavior'] = behavior(declared_methods=declared)
                with self.assertRaises(ValueError):
                    join.run()
        # The second candidate is a constructor, which needs no emitted body of its own, so only the
        # ambiguity can stop the join.
        join = Join(Project(self))
        join.source['files'][0]['methods'].append(authored('A.N2', 4, 4, 16, constructor=True))
        with self.subTest('two equal candidate owners'), self.assertRaises(ValueError):
            join.run()


class AccountingTests(unittest.TestCase):
    def test_a_structural_member_is_audited_with_its_evidence_and_not_counted(self):
        """Job: contract: coverage-tools-measurement.md, a SourceBehavior structural member is accounted with its
        evidence instead of being counted"""
        join = Join(Project(self))
        join.source['behavior'] = behavior(structural_methods=[{'key': 'A::N()', 'reason': 'synthesized accessor'}])
        join.source['files'][0]['methods'] = join.source['files'][0]['methods'][:1]  # nothing authored N
        joined = join.run()
        [audit] = [row for row in joined['accounting'] if row.get('token') == N]
        self.assertEqual('synthesized accessor', audit['sourceBehavior']['reason'])
        self.assertEqual([4], [row['line'] for row in audit['evidence']])
        self.assertEqual({'3': 2}, joined['modules'][0]['lines'])
        self.assertEqual(1, joined['accountingSummary']['total'])

    def test_a_join_that_cannot_account_for_every_point_stops(self):
        """Job: trap: the old test_csharp_join.py rows: a named member without SourceBehavior is never excluded, a
        PDB point the coverage lacks, and an authored method no emitted body maps to each stop the join"""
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
