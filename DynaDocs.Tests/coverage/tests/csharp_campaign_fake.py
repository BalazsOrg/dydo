"""A fake `dotnet` for the C# campaign rows: the SDK's build and test, AltCover's prepare and runner,
and the GateMetrics identity producer, over JSON stand-ins for assemblies and PDBs.

It refuses what the real tools would refuse, so a campaign that calls them wrongly fails here too:
an unknown verb, a producer call without its exact arguments, a runner without its subject, an
input directory that does not exist. Each call is appended to the log; a scenario file steers it."""
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

NAMES = ('dydo', 'DynaDocs.Tests', 'GateMetrics')
PROJECTS = {'DynaDocs.csproj': 'dydo', 'DynaDocs.Tests.csproj': 'DynaDocs.Tests', 'GateMetrics.csproj': 'GateMetrics'}
HOMES = {'dydo': ('bin/Debug/net10.0', 'DynaDocs.Tests/bin/Debug/net10.0'),
         'DynaDocs.Tests': ('DynaDocs.Tests/bin/Debug/net10.0',),
         'GateMetrics': ('DynaDocs.Tests/coverage/metrics/bin/Debug/net10.0',)}
TOKEN = 100663297
MAINTAINED = 'src/A.cs'


def scenario():
    return json.loads(Path(os.environ['FAKE_DOTNET_SCENARIO']).read_text(encoding='utf-8'))


def state_path():
    return Path(os.environ['FAKE_DOTNET_SCENARIO']).with_name('state.json')


def log(argv):
    with Path(os.environ['FAKE_DOTNET_SCENARIO']).with_name('calls.jsonl').open('a', encoding='utf-8') as out:
        out.write(json.dumps({'argv': argv, 'cwd': os.getcwd()}) + '\n')


def generated(name):
    return f'obj/Debug/net10.0/{name}.g.cs'


def methods(root, name, maintained):
    rows = [{'token': TOKEN, 'identity': f'System.Void {name}.C::F()', 'key': f'{name}.C::F',
             'points': [{'path': generated(name), 'origin': 'generated', 'checksum_algorithm': 'SHA256',
                         'checksum': '00', 'line': 1, 'column': 1, 'end_line': 1, 'end_column': 9}]}]
    if maintained and name == 'dydo':
        digest = hashlib.sha256((Path(root) / MAINTAINED).read_bytes()).hexdigest()
        rows.append({'token': TOKEN + 1, 'identity': 'System.Void dydo.A::G()', 'key': 'dydo.A::G',
                     'points': [{'path': MAINTAINED, 'origin': 'maintained', 'checksum_algorithm': 'SHA256',
                                 'checksum': digest, 'line': 2, 'column': 5, 'end_line': 2, 'end_column': 9}]})
    return rows


def build(root, argv, plan):
    project, configuration = argv[1], argv[argv.index('-c') + 1]
    key = {('DynaDocs.sln', 'Debug'): 'sln', ('DynaDocs.Tests/coverage/metrics/GateMetrics.csproj', 'Debug'): 'metrics',
           ('DynaDocs.Tests/coverage/metrics/GateMetrics.csproj', 'Release'): 'producer'}.get((project, configuration))
    if key is None:
        return 1
    # A failed incremental build may leave the outputs of an earlier one: only its exit says it failed.
    status = 1 if key in plan.get('build_fail', []) else 0
    if key == 'producer':
        out = root / 'DynaDocs.Tests/coverage/metrics/bin/Release/net10.0'
        out.mkdir(parents=True, exist_ok=True)
        (out / 'GateMetrics.dll').write_text('producer', encoding='utf-8')
        return status
    for name in (('dydo', 'DynaDocs.Tests') if key == 'sln' else ('GateMetrics',)):
        pdb = {'documents': {str(root / generated(name)): generated(name)},
               'methods': methods(root, name, plan.get('maintained'))}
        if plan.get('maintained') and name == 'dydo':
            pdb['documents'][str(root / MAINTAINED)] = MAINTAINED
        for home in HOMES[name]:
            folder = root / home
            folder.mkdir(parents=True, exist_ok=True)
            write_json(folder / f'{name}.dll', {'name': name, 'mvid': f'mvid-{name}', 'instrumented': False, 'renumber': 0})
            write_json(folder / f'{name}.pdb', pdb)
    return status


def write_json(path, value):
    Path(path).write_text(json.dumps(value, sort_keys=True), encoding='utf-8')


def read_json(path):
    return json.loads(Path(path).read_text(encoding='utf-8'))


def produce(root, argv):
    if len(argv) == 7 and argv[1::2] == ['--assembly', '--root', '--project']:
        assembly = Path(argv[2])
        if Path(argv[4]) != root or Path(argv[6]).name not in PROJECTS or PROJECTS[Path(argv[6]).name] != assembly.stem:
            return 2
        dll, pdb = read_json(assembly), read_json(assembly.with_suffix('.pdb'))
        mvid = dll['mvid'] + ('-post' if (root / '.fake-post-mvid').exists() and dll['name'] == 'dydo' else '')
        facts = {'assembly_name': dll['name'], 'module_id': mvid, 'documents': pdb['documents'],
                 'sha256': hashlib.sha256(assembly.read_bytes()).hexdigest(),
                 'pdb_sha256': hashlib.sha256(assembly.with_suffix('.pdb').read_bytes()).hexdigest(),
                 'methods': [{**row, 'token': row['token'] + dll['renumber']} for row in pdb['methods']]}
        print(json.dumps(facts))
        return 0
    if len(argv) == 5 and argv[1::2] == ['--project', '--root'] and Path(argv[4]) == root:
        name = PROJECTS.get(Path(argv[2]).name)
        if name is None:
            return 2
        print(json.dumps({'files': [], 'generated_files': [generated(name)],
                          'behavior': {'constructors': [], 'fragments': [], 'structural_methods': [],
                                       'declared_methods': []}}))
        return 0
    return 2


def option(argv, name):
    values = [item.split('=', 1)[1] for item in argv if item.startswith(f'--{name}=')]
    return values


def module_xml(root, name, original, plan, edits):
    home = HOMES[name][0]
    path = {'canonical': root / home / f'{name}.dll', 'saved': root / home / '__Saved' / f'{name}.dll',
            'foreign': root / 'elsewhere' / f'{name}.dll'}[plan.get('module_path', 'canonical')]
    digest = hashlib.sha1(original['bytes'].encode('utf-8')).hexdigest().upper()
    digest = '-'.join(digest[index:index + 2] for index in range(0, len(digest), 2))
    rows = [(str(row['token']), row['identity']) for row in original['methods']]
    if name == 'dydo':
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
        if 'bad_hash' in edits:
            digest = '00' + digest[2:]
    methods_xml = ''.join(f'<Method><MetadataToken>{token}</MetadataToken><Name>{identity}</Name></Method>'
                          for token, identity in rows)
    return (f'<Module hash="{digest}"><ModulePath>{path}</ModulePath><ModuleName>{name}</ModuleName>'
            f'<Files /><Classes><Class><Methods>{methods_xml}</Methods></Class></Classes></Module>')


def report(root, plan, edits, target):
    originals = read_json(state_path())
    names = [name for name in NAMES if not (name == 'dydo' and 'missing_module' in edits)]
    if 'ambiguous_module' in edits:
        names.append('dydo')
    body = ''.join(module_xml(root, name, originals[name], plan, edits) for name in names)
    if 'extra_module' in edits:  # a module no original assembly accounts for
        body += module_xml(root, 'GateMetrics', originals['GateMetrics'], plan, edits).replace(
            '<ModuleName>GateMetrics</ModuleName>', '<ModuleName>Stray</ModuleName>')
    Path(target).write_text(f'<CoverageSession><Modules>{body}</Modules></CoverageSession>', encoding='utf-8')


def prepare(root, argv, plan):
    inputs = [Path(item) for item in option(argv, 'inputDirectory')]
    if not inputs or any(not folder.is_dir() for folder in inputs) or '--inplace' not in argv:
        return 1
    originals = {}
    for name in NAMES:
        dll = root / HOMES[name][0] / f'{name}.dll'
        originals[name] = {'bytes': dll.read_text(encoding='utf-8'), 'methods': read_json(dll.with_suffix('.pdb'))['methods']}
    write_json(state_path(), originals)
    change = plan.get('prepare_change')
    for folder in inputs:
        for name in NAMES:
            dll = folder / f'{name}.dll'
            if not dll.is_file():
                continue
            (folder / '__Saved').mkdir(exist_ok=True)
            (folder / '__Saved' / dll.name).write_bytes(dll.read_bytes())
            facts = read_json(dll)
            facts['instrumented'] = True
            if name == 'dydo':
                if change == 'mvid':
                    facts['mvid'] += '-instrumented'
                if change == 'renumber':
                    facts['renumber'] = 1000
                pdb = read_json(dll.with_suffix('.pdb'))
                if change == 'documents':
                    pdb['documents'][str(root / 'obj/extra.g.cs')] = 'obj/extra.g.cs'
                if change == 'point':
                    pdb['methods'][0]['points'][0]['line'] += 1
                if change in ('documents', 'point'):
                    write_json(dll.with_suffix('.pdb'), pdb)
                if change == 'pdb':
                    dll.with_suffix('.pdb').write_text(dll.with_suffix('.pdb').read_text(encoding='utf-8') + ' ',
                                                       encoding='utf-8')
            write_json(dll, facts)
    if change == 'source':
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
    if after == 'producer_mvid':
        (root / '.fake-post-mvid').write_text('', encoding='utf-8')
    if plan.get('collected', True):
        report(root, plan, plan.get('collected_edits', []), output[0])
    return plan.get('runner_exit', status)


def main(argv):
    log(argv)
    root, plan = Path(os.getcwd()).resolve(), scenario()
    if argv and argv[0] == 'build':
        return build(root, argv, plan)
    if argv and argv[0].endswith('GateMetrics.dll'):
        return produce(root, argv)
    if argv and argv[0] == 'test':
        return plan.get('test_exit', 0)
    if argv[:4] == ['tool', 'run', 'altcover', '--']:
        return runner(root, argv[5:], plan) if argv[4:5] == ['runner'] else prepare(root, argv[4:], plan)
    return 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
