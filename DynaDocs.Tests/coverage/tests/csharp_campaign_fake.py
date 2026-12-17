"""A fake `dotnet` for the C# campaign rows: the SDK's build and test, AltCover's prepare and runner,
and the GateMetrics identity producer, over JSON stand-ins for assemblies and PDBs.

It refuses what the real tools would refuse, so a campaign that calls them wrongly fails here too:
an unknown verb, a project or producer that is not the fixture's own file, a producer call without
its exact arguments, a runner without its subject, an input directory that does not exist. Each call
is appended to the log; a scenario file steers it. XML text and attributes are escaped."""
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path
from xml.sax.saxutils import escape, quoteattr

NAMES = ('dydo', 'DynaDocs.Tests', 'GateMetrics')
PROJECTS = {'DynaDocs.csproj': 'dydo', 'DynaDocs.Tests/DynaDocs.Tests.csproj': 'DynaDocs.Tests',
            'DynaDocs.Tests/coverage/metrics/GateMetrics.csproj': 'GateMetrics'}
HOMES = {'dydo': ('bin/Debug/net10.0', 'DynaDocs.Tests/bin/Debug/net10.0'),
         'DynaDocs.Tests': ('DynaDocs.Tests/bin/Debug/net10.0',),
         'GateMetrics': ('DynaDocs.Tests/coverage/metrics/bin/Debug/net10.0',)}
PRODUCER = 'DynaDocs.Tests/coverage/metrics/bin/Release/net10.0/GateMetrics.dll'
TOKEN = 100663297
MAINTAINED = 'src/A.cs'
# The maintained method's one point and its source span (one-based lines, UTF-16 columns).
POINT = {'line': 1, 'column': 19, 'end_line': 1, 'end_column': 22}
SPAN = {'line': 1, 'column': 10, 'end_line': 1, 'end_column': 22}


def here(name):
    return Path(os.environ['FAKE_DOTNET_SCENARIO']).with_name(name)


def read_json(path):
    return json.loads(Path(path).read_text(encoding='utf-8'))


def write_json(path, value):
    Path(path).write_text(json.dumps(value, sort_keys=True), encoding='utf-8')


def generated(name):
    return f'obj/Debug/net10.0/{name}.g.cs'


def methods(root, name, maintained):
    rows = [{'token': TOKEN, 'identity': f'System.Void {name}.C::F()', 'key': f'{name}.C::F',
             'points': [{'path': generated(name), 'origin': 'generated', 'checksum_algorithm': 'SHA256',
                         'checksum': '00', 'line': 1, 'column': 1, 'end_line': 1, 'end_column': 9}]}]
    if maintained and name == 'dydo':
        digest = hashlib.sha256((root / MAINTAINED).read_bytes()).hexdigest()
        rows.append({'token': TOKEN + 1, 'identity': 'System.Void dydo.A::G()', 'key': 'dydo.A::G',
                     'points': [{'path': MAINTAINED, 'origin': 'maintained', 'checksum_algorithm': 'SHA256',
                                 'checksum': digest, **POINT}]})
    return rows


def build(root, argv, plan):
    project, configuration = argv[1], argv[argv.index('-c') + 1]
    if not (root / project).is_file():
        return 1
    key = {('DynaDocs.sln', 'Debug'): 'sln', ('DynaDocs.Tests/coverage/metrics/GateMetrics.csproj', 'Debug'): 'metrics',
           ('DynaDocs.Tests/coverage/metrics/GateMetrics.csproj', 'Release'): 'producer'}.get((project, configuration))
    if key is None:
        return 1
    # A failed incremental build may leave the outputs of an earlier one: only its exit says it failed.
    status = 1 if key in plan.get('build_fail', []) else 0
    if key == 'producer':
        (root / PRODUCER).parent.mkdir(parents=True, exist_ok=True)
        (root / PRODUCER).write_text('producer', encoding='utf-8')
        return status
    for name in {'sln': ('dydo', 'DynaDocs.Tests'), 'metrics': ('GateMetrics',)}[key]:
        write_outputs(root, name, plan)
    return status


def write_outputs(root, name, plan):
    """One assembly and its PDB in each folder the build copies it to; `conflicting_alias` makes the
    second copy a stale one with another MVID."""
    pdb = {'documents': {str(root / generated(name)): generated(name)},
           'methods': methods(root, name, plan.get('maintained'))}
    if plan.get('maintained') and name == 'dydo':
        pdb['documents'][str(root / MAINTAINED)] = MAINTAINED
    for index, home in enumerate(HOMES[name]):
        folder = root / home
        folder.mkdir(parents=True, exist_ok=True)
        stale = index > 0 and plan.get('conflicting_alias')
        write_json(folder / f'{name}.dll', {'name': name, 'mvid': f'mvid-{name}' + ('-stale' if stale else ''),
                                           'instrumented': False, 'renumber': 0})
        write_json(folder / f'{name}.pdb', pdb)


def drift(facts):
    """The identity field the runner asked the producer to misreport after restoration, if any."""
    marker = here('post-drift')
    if facts['assembly_name'] != 'dydo' or not marker.exists():
        return facts
    field, method = marker.read_text(encoding='utf-8'), facts['methods'][0]
    if field == 'mvid':
        facts['module_id'] += '-drift'
    if field == 'token':
        method['token'] += 7
    if field == 'signature':
        method['identity'] += ' '
    if field == 'documents':
        facts['documents'] = {**facts['documents'], '/drift.g.cs': 'obj/drift.g.cs'}
    if field == 'points':
        method['points'][0]['end_column'] += 1
    return facts


def project_name(root, path):
    """The assembly a fixture project file builds, or None for any other path."""
    project = Path(path)
    if not project.is_relative_to(root) or not project.is_file():
        return None
    return PROJECTS.get(project.relative_to(root).as_posix())


def assembly_facts(root, argv):
    assembly = Path(argv[2])
    if Path(argv[4]) != root or project_name(root, argv[6]) != assembly.stem:
        return 2
    dll, pdb = read_json(assembly), read_json(assembly.with_suffix('.pdb'))
    facts = {'assembly_name': dll['name'], 'module_id': dll['mvid'], 'documents': pdb['documents'],
             'sha256': hashlib.sha256(assembly.read_bytes()).hexdigest(),
             'pdb_sha256': hashlib.sha256(assembly.with_suffix('.pdb').read_bytes()).hexdigest(),
             'methods': [{**row, 'token': row['token'] + dll['renumber']} for row in pdb['methods']]}
    print(json.dumps(drift(facts)))
    return 0


def source_facts(root, argv):
    name = project_name(root, argv[2])
    if name is None or Path(argv[4]) != root:
        return 2
    files = []
    if name == 'dydo' and (root / MAINTAINED).is_file():
        files = [{'path': MAINTAINED, 'methods': [{'id': 'A.G()', **SPAN, 'cognitive': 0, 'policy_cc': 1,
                                                   'parameters': 0, 'constructor': False}]}]
    print(json.dumps({'files': files, 'generated_files': [generated(name)],
                      'behavior': {'constructors': [], 'fragments': [], 'structural_methods': [],
                                   'declared_methods': []}}))
    return 0


def produce(root, argv):
    if Path(argv[0]) != root / PRODUCER or not Path(argv[0]).is_file():
        return 2  # dotnet cannot launch a producer that is not the one the campaign built
    if len(argv) == 7 and argv[1::2] == ['--assembly', '--root', '--project']:
        return assembly_facts(root, argv)
    if len(argv) == 5 and argv[1::2] == ['--project', '--root']:
        return source_facts(root, argv)
    return 2


def option(argv, name):
    return [item.split('=', 1)[1] for item in argv if item.startswith(f'--{name}=')]


def method_xml(token, identity, maintained, hits):
    points = ''
    if maintained:
        points = (f'<SequencePoints><SequencePoint vc="{hits}" uspid="1" ordinal="0" offset="0" '
                  f'sl="{POINT["line"]}" sc="{POINT["column"]}" el="{POINT["end_line"]}" '
                  f'ec="{POINT["end_column"]}" fileid="1" /></SequencePoints>')
    return f'<Method><MetadataToken>{escape(token)}</MetadataToken><Name>{escape(identity)}</Name>{points}</Method>'


def edited_rows(rows, edits):
    """The dydo module's (token, signature) rows with the scenario's edits applied."""
    if 'unknown_token' in edits:
        rows[0] = (str(TOKEN + 50), rows[0][1])
    if 'wrong_name' in edits:
        rows[0] = (rows[0][0], rows[0][1] + ' ')
    if 'duplicate_token' in edits:
        rows.append(rows[0])
    if 'non_decimal' in edits:
        rows[0] = (hex(int(rows[0][0])), rows[0][1])  # the same token, not in decimal
    if 'drop_method' in edits:
        rows = rows[1:]
    return rows


def module_hash(text):
    """AltCover's form of a module's SHA-1: upper-case byte pairs joined by dashes."""
    digest = hashlib.sha1(text.encode('utf-8')).hexdigest().upper()
    return '-'.join(digest[index:index + 2] for index in range(0, len(digest), 2))


def module_xml(root, name, original, plan, edits, hits):
    home = HOMES[name][0]
    path = {'canonical': root / home / f'{name}.dll', 'saved': root / home / '__Saved' / f'{name}.dll',
            'foreign': root / 'elsewhere' / f'{name}.dll'}[plan.get('module_path', 'canonical')]
    digest = module_hash(original['bytes'])
    rows = [(str(row['token']), row['identity']) for row in original['methods']]
    if name == 'dydo':
        rows = edited_rows(rows, edits)
        digest = '00' + digest[2:] if 'bad_hash' in edits else digest
    files = ''
    if name == 'dydo' and plan.get('maintained'):
        files = f'<File uid="1" fullPath={quoteattr(str(root / MAINTAINED))} />'
    body = ''.join(method_xml(token, identity, token == str(TOKEN + 1), hits) for token, identity in rows)
    return (f'<Module hash={quoteattr(digest)}><ModulePath>{escape(str(path))}</ModulePath>'
            f'<ModuleName>{escape(name)}</ModuleName><Files>{files}</Files>'
            f'<Classes><Class><Methods>{body}</Methods></Class></Classes></Module>')


def report(root, plan, edits, target, hits=0):
    originals = read_json(here('state.json'))['originals']
    names = [name for name in NAMES if not (name == 'dydo' and 'missing_module' in edits)]
    if 'ambiguous_module' in edits:
        names.append('dydo')
    body = ''.join(module_xml(root, name, originals[name], plan, edits, hits) for name in names)
    if 'extra_module' in edits:  # a module no original assembly accounts for
        body += module_xml(root, 'GateMetrics', originals['GateMetrics'], plan, edits, hits).replace(
            '<ModuleName>GateMetrics</ModuleName>', '<ModuleName>Stray</ModuleName>')
    Path(target).write_text(f'<CoverageSession><Modules>{body}</Modules></CoverageSession>', encoding='utf-8')


def change_pdb(root, pdb_path, change):
    """The scenario's change to dydo's PDB during instrumentation, if it names one."""
    if change == 'pdb':
        pdb_path.write_text(pdb_path.read_text(encoding='utf-8') + ' ', encoding='utf-8')
    if change not in ('documents', 'point'):
        return
    pdb = read_json(pdb_path)
    if change == 'documents':
        pdb['documents'][str(root / 'obj/extra.g.cs')] = 'obj/extra.g.cs'
    else:
        pdb['methods'][0]['points'][0]['line'] += 1
    write_json(pdb_path, pdb)


def instrument(root, dll, change):
    facts = read_json(dll)
    facts['instrumented'] = True
    if facts['name'] == 'dydo':
        facts['mvid'] += '-instrumented' if change == 'mvid' else ''
        facts['renumber'] = 1000 if change == 'renumber' else facts['renumber']
        change_pdb(root, dll.with_suffix('.pdb'), change)
    write_json(dll, facts)


def remember_originals(root, inputs):
    """What the outputs held before instrumenting: each assembly's text and methods, and every
    output file's bytes, for the rows that check restoration."""
    originals = {name: {'bytes': (root / HOMES[name][0] / f'{name}.dll').read_text(encoding='utf-8'),
                        'methods': read_json(root / HOMES[name][0] / f'{name}.pdb')['methods']} for name in NAMES}
    files = {}
    for folder in inputs:
        files.update({path.relative_to(root).as_posix(): path.read_text(encoding='utf-8')
                      for path in sorted(folder.iterdir()) if path.suffix in ('.dll', '.pdb')})
    write_json(here('state.json'), {'originals': originals, 'files': files})


def instrument_folder(root, folder, change):
    """AltCover's --inplace: keep each original in the `__Saved` sibling, then instrument it."""
    for dll in (folder / f'{name}.dll' for name in NAMES):
        if dll.is_file():
            (folder / '__Saved').mkdir(exist_ok=True)
            (folder / '__Saved' / dll.name).write_bytes(dll.read_bytes())
            instrument(root, dll, change)


def prepare(root, argv, plan):
    inputs = [Path(item) for item in option(argv, 'inputDirectory')]
    if not inputs or any(not folder.is_dir() for folder in inputs) or '--inplace' not in argv:
        return 1
    remember_originals(root, inputs)
    for folder in inputs:
        instrument_folder(root, folder, plan.get('prepare_change'))
    if plan.get('prepare_change') == 'source':
        (root / MAINTAINED).write_text('// rewritten\n', encoding='utf-8')
    results = Path(option(argv, 'report')[0]).parent
    if plan.get('verdict_unwritable'):
        (results / 'subject.json').mkdir()
    if not plan.get('no_template'):  # a prepare that fails may still have written its template
        report(root, plan, plan.get('template_edits', []), option(argv, 'report')[0])
    return plan.get('prepare_exit', 0)


def runner(root, argv, plan):
    split = argv.index('--')
    head, subject = argv[:split], argv[split + 1:]
    executable, output = option(head, 'executable'), option(head, 'outputFile')
    if len(executable) != 1 or len(output) != 1 or not subject:
        return 1
    status = 0
    if not plan.get('skip_subject'):
        status = subprocess.run([executable[0], *subject], cwd=option(head, 'workingDirectory')[0]).returncode
    after = plan.get('runner_change')
    if after == 'source':
        (root / MAINTAINED).write_text('// changed during the run\n', encoding='utf-8')
    if after == 'staged_dll':
        staged = Path(output[0]).parent / 'originals/bin/Debug/net10.0/dydo.dll'
        staged.write_text(staged.read_text(encoding='utf-8') + ' ', encoding='utf-8')
    if after == 'pdb':  # the instrumented output's PDB, which restoration must put back
        pdb = root / 'bin/Debug/net10.0/dydo.pdb'
        pdb.write_text(pdb.read_text(encoding='utf-8') + ' ', encoding='utf-8')
    if plan.get('post_drift'):
        here('post-drift').write_text(plan['post_drift'], encoding='utf-8')
    if plan.get('collected', True):
        report(root, plan, plan.get('collected_edits', []), output[0], plan.get('hits', 0))
    return plan.get('runner_exit', status)


def main(argv):
    if argv == ['--fixture-probe']:  # the fixture's setup check, never a campaign call
        print('fixture-probe')
        return 0
    with here('calls.jsonl').open('a', encoding='utf-8') as out:
        out.write(json.dumps({'argv': argv, 'cwd': os.getcwd()}) + '\n')
    root, plan = Path(os.getcwd()).resolve(), read_json(os.environ['FAKE_DOTNET_SCENARIO'])
    if argv and argv[0] == 'build':
        return build(root, argv, plan)
    if argv and argv[0].endswith('.dll'):
        return produce(root, argv)
    if argv[:2] == ['test', 'DynaDocs.sln'] and (root / 'DynaDocs.sln').is_file():
        return plan.get('test_exit', 0)
    if argv[:4] == ['tool', 'run', 'altcover', '--']:
        return runner(root, argv[5:], plan) if argv[4:5] == ['runner'] else prepare(root, argv[4:], plan)
    return 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
