"""Portable-PDB document origins and the assembly identity facts, from the built GateMetrics producer's
`--project` and `--assembly` modes (coverage-tools-measurement.md "Portable-PDB document origins").

One compiled fixture project holds maintained sources, a compiled file under an `obj` segment, a maintained
file whose folder and name only look generated, and a package's own source, from the fixture package the
fixtures pack into a scratch feed."""
import hashlib
import json
import shutil
import unittest
from xml.sax.saxutils import escape, quoteattr

from gatemetrics_fixtures import (FIXTURE_PACKAGE, PRODUCER_ROWS, PACKAGE_REFERENCE, build, built, compiled,
                                  fixture_packages, output_assembly, producer, project_root, run, write_project)

PACKAGE_FILE = f'{FIXTURE_PACKAGE}/build/net8.0/Packaged.cs'
PACKAGE_IDENTITY = f'nuget:{PACKAGE_FILE}'
MAINTAINED = ['Async.cs', 'Dynamic.cs', 'Operators.cs', 'PartialA.cs', 'PartialB.cs', 'Records.cs',
              'objective/Named.g.cs']


def points_of(emitted, identity_part):
    return [point for row in emitted['methods'] if identity_part in row['identity'] for point in row['points']]


@PRODUCER_ROWS
class OriginTests(unittest.TestCase):
    def test_each_document_is_classified_by_its_origin_with_its_identity(self):
        """Job: contract: coverage-tools-measurement.md, a document under the root with no obj segment is
        maintained, under the root with one is generated, both by root-relative path; one under a locked package
        folder is package, as nuget:<package>/<version>/<path>"""
        facts = compiled()
        root, emitted = facts['root'], facts['emitted']
        expected = {str(root / path): path for path in [*MAINTAINED, 'obj/Gen.cs']}
        expected[str(fixture_packages() / PACKAGE_FILE)] = PACKAGE_IDENTITY
        self.assertEqual(expected, emitted['documents'])
        for part, origin, path in (('Generated::', 'generated', 'obj/Gen.cs'),
                                   ('Packaged::', 'package', PACKAGE_IDENTITY),
                                   ('Named::', 'maintained', 'objective/Named.g.cs')):
            with self.subTest(part):
                points = points_of(emitted, part)
                self.assertTrue(points)
                self.assertEqual({(origin, path)}, {(point['origin'], point['path']) for point in points})

    def test_only_maintained_documents_are_measured_sources(self):
        """Job: contract: coverage-tools-measurement.md, origin, never name, suffix or folder prefix, decides: the
        project's measured files are the maintained ones, and the generated and package documents are listed apart"""
        source = compiled()['source']
        self.assertEqual(MAINTAINED, [row['path'] for row in source['files']])
        self.assertTrue({'obj/Gen.cs', PACKAGE_IDENTITY} <= set(source['generated_files']))
        self.assertFalse(set(MAINTAINED) & set(source['generated_files']))

    def test_a_document_of_no_known_origin_exits_2_naming_its_url(self):
        """Job: contract: coverage-tools-measurement.md, anything else exits 2 with a message ending
        `outside inventory root: <exact URL>`: a package document the owning project's assets do not lock, a
        project never restored, and a compiled source outside the root"""
        facts = compiled()
        url = str(fixture_packages() / PACKAGE_FILE)
        restored = write_project(project_root('restored-elsewhere'), sources={'Other.cs': 'public class Other { }'})
        build(restored, restore_only=True)
        unrestored = write_project(project_root('never-restored'), sources={'Other.cs': 'public class Other { }'})
        outside_root = project_root('outside-source')
        external = outside_root.parent / 'external' / 'External.cs'
        external.parent.mkdir()
        external.write_text('public class External { }', encoding='utf-8')
        outside = write_project(outside_root, items=f'<Compile Include={quoteattr(str(external))} />',
                                properties='<EnableDefaultCompileItems>false</EnableDefaultCompileItems>')
        build(outside, restore_only=True)
        cases = {'assets of another project': (('--assembly', facts['assembly'], '--root', facts['root'], '--project', restored), url),
                 'a project never restored': (('--assembly', facts['assembly'], '--root', facts['root'], '--project', unrestored), url),
                 'a source outside the root': (('--project', outside, '--root', outside_root), str(external))}
        for name, (args, named) in cases.items():
            with self.subTest(name):
                result = run(*args)
                self.assertEqual((2, ''), (result.returncode, result.stdout.strip()))
                self.assertTrue(result.stderr.strip().endswith(f'outside inventory root: {named}'), result.stderr)


    def test_origin_ignores_disk_existence_and_finds_an_obj_segment_anywhere(self):
        """Job: contract: coverage-tools-measurement.md, origin is never on-disk existence: a maintained source
        deleted after compilation keeps its origin; and any obj path segment, not only the first, is generated"""
        def remove_source(root):
            (root / 'Gone.cs').unlink()

        sources = {'Gone.cs': 'public sealed class Gone { public int Value() => 1; }',
                   'deep/obj/Nested.cs': 'public sealed class Nested { public int Value() => 2; }'}
        items = ''.join(f'<Compile Include="{path}" />' for path in sources)
        facts = built('shifted', sources, items, remove_source)
        result = facts['run']
        self.assertEqual(0, result.returncode, result.stderr)
        emitted = json.loads(result.stdout)
        for part, origin, path in (('Gone::', 'maintained', 'Gone.cs'), ('Nested::', 'generated', 'deep/obj/Nested.cs')):
            with self.subTest(part):
                points = points_of(emitted, part)
                self.assertTrue(points)
                self.assertEqual({(origin, path)}, {(point['origin'], point['path']) for point in points})

    def test_a_package_layout_outside_the_locked_package_folders_is_no_package(self):
        """Job: contract: coverage-tools-measurement.md, package origin needs a document under a packageFolders
        entry of the owning project's locked assets: a file laid out as a locked library's, but elsewhere, exits 2
        naming its URL"""
        lookalike = project_root('lookalike-feed') / FIXTURE_PACKAGE / 'build/net8.0/Lookalike.cs'
        lookalike.parent.mkdir(parents=True)
        lookalike.write_text('public sealed class Lookalike { public int Value() => 3; }', encoding='utf-8')
        items = (f'<Compile Include={quoteattr(str(lookalike))} />'
                 + PACKAGE_REFERENCE)
        result = built('lookalike', {'Own.cs': 'public sealed class Own { }'}, items)['run']
        self.assertEqual((2, ''), (result.returncode, result.stdout.strip()))
        self.assertTrue(result.stderr.strip().endswith(f'outside inventory root: {lookalike}'), result.stderr)


@PRODUCER_ROWS
class ContainmentTests(unittest.TestCase):
    def test_an_ancestors_response_file_cannot_move_a_fixtures_restore_or_build(self):
        """Job: contract: DYD-1781's write boundary, a Directory.Build.rsp above a fixture, which MSBuild would
        find by walking up and read as switches, cannot redirect its restore's log or its build's output"""
        ancestor = project_root('response-ancestor')
        sentinel = ancestor.parent / 'response-sentinel'
        (ancestor / 'Directory.Build.rsp').write_text(f'-p:OutputPath={sentinel}/output/\n-bl:{sentinel}/msbuild.binlog\n',
                                                     encoding='utf-8')
        root = project_root('response-contained', parent=ancestor)
        project = write_project(root, sources={'Only.cs': 'public sealed class Only { }'})
        build(project, restore_only=True)
        self.assertFalse(sentinel.exists(), 'the restore wrote outside its fixture')
        build(project)
        self.assertFalse(sentinel.exists(), 'the build wrote outside its fixture')
        self.assertTrue(output_assembly(root).is_file())

    def test_an_ancestors_central_package_file_cannot_move_a_fixtures_output(self):
        """Job: contract: DYD-1781's write boundary, a Directory.Packages.props above a fixture, which MSBuild's
        NuGet import would find by walking up, cannot redirect its build or workspace evaluation outside it"""
        ancestor = project_root('ancestor')
        sentinel = ancestor.parent / 'sentinel'
        (ancestor / 'Directory.Packages.props').write_text(
            f'<Project><PropertyGroup><OutputPath>{escape(str(sentinel))}/</OutputPath></PropertyGroup></Project>',
            encoding='utf-8')
        root = project_root('contained', parent=ancestor)
        project = write_project(root, sources={'Only.cs': 'public sealed class Only { }'})
        build(project)
        facts = run('--project', project, '--root', root)
        self.assertEqual(0, facts.returncode, facts.stderr)
        self.assertFalse(sentinel.exists(), 'the build wrote outside its fixture')
        self.assertTrue(output_assembly(root).is_file())
        self.assertTrue(json.loads(facts.stdout)['assembly'].startswith(str(root) + '/'))


@PRODUCER_ROWS
class IdentityFactTests(unittest.TestCase):
    def test_the_assembly_facts_name_the_exact_assembly_and_pdb(self):
        """Job: contract: coverage-tools-measurement.md "The C# campaign", the identity the campaign compares
        holds the assembly's and PDB's SHA-256 and its root-relative path; the reader also takes its SHA-1"""
        facts = compiled()
        emitted, assembly = facts['emitted'], facts['assembly']
        raw, pdb = assembly.read_bytes(), assembly.with_suffix('.pdb').read_bytes()
        self.assertEqual(('Subject', assembly.relative_to(facts['root']).as_posix(), len(raw)),
                         (emitted['assembly_name'], emitted['path'], emitted['bytes']))
        self.assertEqual((hashlib.sha256(raw).hexdigest(), hashlib.sha256(pdb).hexdigest(), hashlib.sha1(raw).hexdigest()),
                         (emitted['sha256'], emitted['pdb_sha256'], emitted['sha1']))
        self.assertEqual(len(emitted['methods']), len({row['token'] for row in emitted['methods']}))

    def test_an_assembly_without_its_portable_pdb_exits_2(self):
        """Job: trap: the old test_csharp_metrics.py row, the exact assembly and its portable PDB are both
        required"""
        facts = compiled()
        alone = facts['root'] / 'nopdb' / 'Subject.dll'
        alone.parent.mkdir(exist_ok=True)
        shutil.copy2(facts['assembly'], alone)
        result = run('--assembly', alone, '--root', facts['root'], '--project', facts['project'])
        self.assertEqual((2, ''), (result.returncode, result.stdout.strip()))

    def test_a_producer_missing_its_csharp_workspace_service_exits_2(self):
        """Job: trap: the old test_csharp_metrics.py row, a producer that cannot load the C# workspace services
        exits 2 rather than falling back to syntax-only facts"""
        facts = compiled()
        isolated = facts['root'].parent / 'producer-without-workspace'
        shutil.copytree(producer().parent, isolated)
        (isolated / 'Microsoft.CodeAnalysis.CSharp.Workspaces.dll').unlink()
        result = run('--project', facts['project'], '--root', facts['root'], dll=isolated / producer().name)
        self.assertEqual((2, ''), (result.returncode, result.stdout.strip()))


if __name__ == '__main__':
    unittest.main()
