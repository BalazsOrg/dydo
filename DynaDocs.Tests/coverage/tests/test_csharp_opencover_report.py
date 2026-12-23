"""Reading an AltCover OpenCover report strictly, by original module identity and MethodDef token
(coverage-tools-measurement.md "OpenCover and MethodDef token schema").

Each rejection row changes one element of a report the reader accepts, so only the rule that element
breaks can refuse it."""
import unittest

from csharp_join_fixtures import (G, M, N, P, SEQUENCE, SIGNATURES, Project, branch, method_xml, report, sequence,
                                  standard_methods)

BRANCH = ('vc', 'uspid', 'fileid', 'sl', 'offset', 'offsetend', 'path', 'ordinal')

ALIASES = ['bin/A.dll']


def read(project, xml, aliases=ALIASES, excluded=frozenset()):
    from csharp_join import coverage_methods
    return coverage_methods(xml, project.root, project.assembly(), aliases, excluded)


class AcceptedReportTests(unittest.TestCase):
    def test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches(self):
        """Job: contract: coverage-tools-measurement.md, the reader takes each method by its decimal MetadataToken
        and original signature, keeping its sequence lines' visit counts and every native branch"""
        project = Project(self)
        joined = read(project, report(project))
        self.assertEqual({SIGNATURES[M], SIGNATURES[N]}, set(joined))
        row = joined[SIGNATURES[M]]
        self.assertEqual(M, row['token'])
        self.assertEqual({'3': 2}, row['files']['src/A.cs']['Lines'])
        self.assertEqual([(7, 3, 0), (8, 3, 1)], [(item['Uspid'], item['Line'], item['Hits'])
                                                  for item in row['files']['src/A.cs']['Branches']])
        self.assertEqual({'4': 0}, joined[SIGNATURES[N]]['files']['src/A.cs']['Lines'])

    def test_the_report_carries_no_native_complexity_of_its_own(self):
        """Job: trap: the old test_csharp_join.py row, AltCover's cyclomaticComplexity is not a measurement; the
        reader keeps none of it, so policy CC comes only from the source facts"""
        project = Project(self)
        row = read(project, report(project))[SIGNATURES[M]]
        self.assertEqual({'token', 'files'}, set(row))

    def test_distinct_sequence_points_on_one_line_are_one_line_at_its_highest_visit_count(self):
        """Job: contract: coverage-tools-measurement.md, only a duplicate (path, uspid, ordinal, offset, sl) is
        rejected, so two points on one line that differ in ordinal and offset are read as that line"""
        project = Project(self)
        rows = [sequence(1, 4, vc=1), sequence(1, 4, vc=5, ordinal=1, offset=6)]
        joined = read(project, report(project, {**standard_methods(), N: method_xml(N, rows)}))
        self.assertEqual({'4': 5}, joined[SIGNATURES[N]]['files']['src/A.cs']['Lines'])

    def test_a_method_with_no_maintained_point_is_not_required(self):
        """Job: contract: coverage-tools-measurement.md, eligible means at least one maintained point, so a
        generated-only or package-only method may be absent from the report"""
        project = Project(self)
        methods = standard_methods()
        del methods[G], methods[P]
        self.assertEqual({SIGNATURES[M], SIGNATURES[N]}, set(read(project, report(project, methods))))

    def test_a_structural_member_is_not_required(self):
        """Job: contract: coverage-tools-measurement.md, a SourceBehavior structural member is not eligible, so its
        token may be absent; without that classification the same absence fails"""
        from csharp_join import coverage_methods, excluded_physical_tokens
        project = Project(self)
        methods = standard_methods()
        del methods[N]
        behavior = {'structural_methods': [{'key': 'A::N()', 'reason': 'semantic synthesized member'}]}
        excluded = excluded_physical_tokens({'behavior': behavior}, project.assembly())
        self.assertEqual({N}, excluded)
        self.assertEqual({SIGNATURES[M]}, set(coverage_methods(report(project, methods), project.root,
                                                               project.assembly(), ALIASES, excluded)))
        with self.assertRaises(ValueError):
            read(project, report(project, methods))


class RejectedReportTests(unittest.TestCase):
    """Each report is a measurement error, never a coverage number."""

    def assert_rejected(self, cases):
        for name, (project, xml, aliases) in cases.items():
            with self.subTest(name), self.assertRaises(ValueError):
                read(project, xml, aliases)

    def test_the_module_must_be_the_one_original_assembly(self):
        """Job: contract: coverage-tools-measurement.md, exactly one Module named as the assembly, under a known
        ModulePath alias, whose hash is the original assembly's SHA-1"""
        project = Project(self)
        self.assert_rejected({
            'no module of that name': (project, report(project, module_name='B'), ALIASES),
            'two modules of that name': (project, report(project, modules=2), ALIASES),
            'an unknown alias': (project, report(project), ['other/A.dll']),
            'another hash': (project, report(project, sha1='0' * 40), ALIASES)})

    def test_each_report_file_must_be_a_pdb_document_once(self):
        """Job: contract: coverage-tools-measurement.md, each File has a unique uid and a fullPath in the
        assembly's PDB document table"""
        project = Project(self)
        url = project.urls['src/A.cs']
        files = [('1', url), ('2', project.urls['obj/G.cs']), ('3', project.urls['nuget:p/1.0/build/P.cs'])]
        # Each extra row is one no point refers to, so only the file rule can refuse it.
        self.assert_rejected({
            'a duplicate uid': (project, report(project, files=[*files, ('1', url)]), ALIASES),
            'no uid': (project, report(project, files=[*files, (None, url)]), ALIASES),
            'no fullPath': (project, report(project, files=[*files, ('9', None)]), ALIASES),
            'outside the PDB documents': (project, report(project, files=[*files, ('9', url.replace('A.cs', 'B.cs'))]),
                                          ALIASES)})

    def test_each_method_must_carry_a_known_unique_token_and_its_signature(self):
        """Job: contract: coverage-tools-measurement.md, a decimal MetadataToken and the original emitted
        signature; a duplicate token or a signature mismatch is rejected"""
        project = Project(self)
        renamed, hexadecimal, twice = standard_methods(), standard_methods(), standard_methods()
        renamed[M] = method_xml(M, [sequence(1, 3)], name='System.Int32 A::Other(System.Boolean)')
        hexadecimal[M] = hexadecimal[M].replace(f'<MetadataToken>{M}<', f'<MetadataToken>+{M}<')
        twice = [*twice.values(), method_xml(M, [sequence(1, 3, uspid=40)])]
        self.assert_rejected({'a signature mismatch': (project, report(project, renamed), ALIASES),
                              'a signed token': (project, report(project, hexadecimal), ALIASES),
                              'a duplicate token': (project, report(project, twice), ALIASES)})

    def test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique(self):
        """Job: contract: coverage-tools-measurement.md, a SequencePoint carries all nine fields, nonnegative with
        sl at least 1, on a (file, line) the PDB owns, and no duplicate (path, uspid, ordinal, offset, sl)"""
        project = Project(self)
        cases = {f'no {field}': [sequence(1, 4, **{field: None})] for field in SEQUENCE}
        cases.update({'a negative visit count, as AltCover once wrote': [sequence(1, 4, vc=-2)],
                 'a negative column': [sequence(1, 4, sc=-1)], 'line 0': [sequence(1, 4, sl=0)],
                 'a line the PDB does not own': [sequence(1, 5)],
                 'a file the PDB point is not in': [sequence(2, 4)],
                 'a duplicate identity': [sequence(1, 4), sequence(1, 4, vc=3)]})
        self.assert_rejected({name: (project, report(project, {**standard_methods(), N: method_xml(N, rows)}), ALIASES)
                              for name, rows in cases.items()})

    def test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module(self):
        """Job: contract: coverage-tools-measurement.md, a BranchPoint carries all eight fields, on a (file, line)
        the PDB owns, with a uspid not already seen in the module"""
        project = Project(self)
        cases = {f'no {field}': [branch(1, 4, 50, 0, **{field: None})] for field in BRANCH}
        cases.update({
                 'a line the PDB does not own': [branch(1, 5, 50, 0)],
                 'the right line in another file': [branch(2, 4, 50, 0)],
                 'a uspid another method used': [branch(1, 4, 7, 0)],
                 'a negative offset': [branch(1, 4, 50, 0, offset=-1)]})
        self.assert_rejected({name: (project, report(project, {**standard_methods(), N: method_xml(
            N, [sequence(1, 4)], rows)}), ALIASES) for name, rows in cases.items()})

    def test_an_eligible_token_missing_from_the_report_fails(self):
        """Job: contract: coverage-tools-measurement.md, every eligible original token must appear in the report;
        a missing one fails"""
        project = Project(self)
        methods = standard_methods()
        del methods[N]
        with self.assertRaises(ValueError):
            read(project, report(project, methods))


if __name__ == '__main__':
    unittest.main()
