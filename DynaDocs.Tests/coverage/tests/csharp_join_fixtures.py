"""Made-up assemblies, portable-PDB facts and OpenCover reports for the C# join rows (DYD-3402).

One project root holds `bin/A.dll` and three documents, each with its own origin:
- `src/A.cs`, maintained;
- `obj/G.cs`, generated (under the root, with an `obj` segment);
- a package file outside the root, `nuget:p/1.0/build/P.cs`.

`A::M` and `A::N` are maintained methods, `A::G` is generated only, and `A::P` is package only. Nothing
here reads the environment; every file lives under the case's own temp folder. Every path and name is
serialized into the report XML, quoted or escaped, so any legal path character keeps the report well formed."""
import hashlib
from pathlib import Path
import sys
import tempfile
from xml.sax.saxutils import escape, quoteattr

TOOLS = Path(__file__).resolve().parents[1]
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

M, N, G, P = 100663297, 100663298, 100663299, 100663300
SIGNATURES = {M: 'System.Int32 A::M(System.Boolean)', N: 'System.Void A::N()', G: 'System.Void A::G()',
              P: 'System.Void A::P()'}
SOURCE = ('namespace Demo;\n'
          'class A {\n'
          '    int M(bool b) => b ? 1 : 2;\n'
          '    void N() { }\n'
          '}\n')
SEQUENCE = ('vc', 'uspid', 'ordinal', 'offset', 'sl', 'sc', 'el', 'ec', 'fileid')


class Project:
    """A case's project root and the facts the campaign would hand the join for it."""

    def __init__(self, case):
        temp = Path(tempfile.gettempdir()).resolve()
        if temp.parent == temp:  # checked before anything is allocated there
            raise RuntimeError(f'the temp folder resolves to the filesystem root {temp}')
        holder = tempfile.TemporaryDirectory(prefix='dydo-csharp-join-', dir=temp)
        case.addCleanup(holder.cleanup)
        base = Path(holder.name).resolve()
        self.root = base / 'project'
        for relative, raw in (('bin/A.dll', b'original assembly'), ('src/A.cs', SOURCE.encode()),
                              ('obj/G.cs', b'// generated\n')):
            (self.root / relative).parent.mkdir(parents=True, exist_ok=True)
            (self.root / relative).write_bytes(raw)
        self.package = base / 'packages/p/1.0/build/P.cs'
        self.package.parent.mkdir(parents=True)
        self.package.write_text('// package\n', encoding='utf-8')
        self.urls = {'src/A.cs': str(self.root / 'src/A.cs'), 'obj/G.cs': str(self.root / 'obj/G.cs'),
                     'nuget:p/1.0/build/P.cs': str(self.package)}
        self.sha1 = hashlib.sha1(b'original assembly').hexdigest()

    def assembly(self, methods=None):
        """The assembly facts: name, original SHA-1, PDB document table and each method's points."""
        def method(token, path, origin, line):
            return {'token': token, 'identity': SIGNATURES[token], 'key': SIGNATURES[token].split(' ', 1)[1],
                    'points': [{'path': path, 'origin': origin, 'line': line}]}
        rows = [method(M, 'src/A.cs', 'maintained', 3), method(N, 'src/A.cs', 'maintained', 4),
                method(G, 'obj/G.cs', 'generated', 1), method(P, 'nuget:p/1.0/build/P.cs', 'package', 1)]
        return {'assembly_name': 'A', 'sha1': self.sha1,
                'documents': {url: path for path, url in self.urls.items()},
                'methods': rows if methods is None else methods}


def sequence(file_uid, at_line, **changes):
    """A SequencePoint; a change to None leaves that field out."""
    values = dict(vc=1, uspid=at_line, ordinal=0, offset=0, sl=at_line, sc=4, el=at_line, ec=20, fileid=file_uid)
    values.update(changes)
    return '<SequencePoint ' + ' '.join(f'{key}="{value}"' for key, value in values.items()
                                        if value is not None) + ' />'


def branch(file_uid, at_line, branch_uspid, branch_path, **changes):
    """A BranchPoint; a change to None leaves that field out."""
    values = dict(vc=branch_path, uspid=branch_uspid, ordinal=branch_path, offset=2, sl=at_line, path=branch_path,
                  offsetend=4 + branch_path, fileid=file_uid)
    values.update(changes)
    return '<BranchPoint ' + ' '.join(f'{key}="{value}"' for key, value in values.items()
                                      if value is not None) + ' />'


def method_xml(token, sequences, branches=(), name=None):
    """One Method as AltCover writes it, its own cyclomatic complexity included."""
    return (f'<Method cyclomaticComplexity="9"><MetadataToken>{token}</MetadataToken>'
            f'<Name>{escape(name or SIGNATURES[token])}</Name>'
            f'<SequencePoints>{"".join(sequences)}</SequencePoints>'
            f'<BranchPoints>{"".join(branches)}</BranchPoints></Method>')


def standard_methods():
    """The report's methods as AltCover writes them for the project, keyed by token."""
    return {M: method_xml(M, [sequence(1, 3, vc=2)], [branch(1, 3, 7, 0), branch(1, 3, 8, 1)]),
            N: method_xml(N, [sequence(1, 4, vc=0)]),
            G: method_xml(G, [sequence(2, 1, uspid=20)]),
            P: method_xml(P, [sequence(3, 1, uspid=30)])}


def report(project, methods=None, module_name='A', module_path=None, sha1=None, files=None, modules=1):
    """An OpenCover session holding the project's module `modules` times."""
    methods = standard_methods() if methods is None else methods
    files = files if files is not None else [('1', project.urls['src/A.cs']), ('2', project.urls['obj/G.cs']),
                                             ('3', project.urls['nuget:p/1.0/build/P.cs'])]
    file_rows = ''.join('<File' + ('' if uid is None else f' uid="{uid}"')
                        + ('' if url is None else f' fullPath={quoteattr(url)}') + ' />' for uid, url in files)
    module = (f'<Module hash="{project.sha1 if sha1 is None else sha1}">'
              f'<ModulePath>{escape(str(module_path or project.root / "bin/A.dll"))}</ModulePath>'
              f'<ModuleName>{module_name}</ModuleName><Files>{file_rows}</Files>'
              f'<Classes><Class><Methods>{"".join(methods.values() if isinstance(methods, dict) else methods)}'
              '</Methods></Class></Classes></Module>')
    return f'<CoverageSession><Modules>{module * modules}</Modules></CoverageSession>'
