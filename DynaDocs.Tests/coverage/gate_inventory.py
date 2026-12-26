"""Whole source inventory, explicit uncertain joins, and semantic graph cycles."""
import hashlib
import re
from pathlib import Path, PurePosixPath

from inventory import build_file_rows, checked_paths, language_of, source_fingerprint
from sync_testing_example import EXAMPLE_FOLDER, RUNNER_FILES, SOURCE_FOLDER


def test_project_role(value, packages):
    value = value.lower()
    if value not in ('', 'false', 'true'):
        raise ValueError('Unknown evaluated IsTestProject value')
    if 'microsoft.net.test.sdk' in {name.lower() for name in packages} and value != 'true':
        raise ValueError('Declared test SDK lacks its restored evaluated test-project role')
    return value == 'true'


def assembly_path(root, value):
    root = root.resolve()
    target = Path(value)
    target = target.resolve() if target.is_absolute() else (root / target).resolve()
    if not target.is_relative_to(root):
        raise ValueError('Assembly target path escapes repository root')
    return target.relative_to(root).as_posix()


def _role(relative, language, projects, test_files):
    owners = [project for project in projects if relative in project['compile']]
    if language == 'cs':
        if not owners:
            return 'unknown', [], {'path': relative, 'type': 'missing-evaluated-compile'}
        if len({owner['test'] for owner in owners}) != 1:
            return 'unknown', owners, {'path': relative, 'type': 'ambiguous-compile-role',
                                       'projects': [owner['path'] for owner in owners]}
        return ('test' if owners[0]['test'] else 'target'), owners, None
    return ('test' if relative in test_files else 'target'), [], None


# Each file of the shipped example runner, by the canonical file it copies.
_DERIVED = {f'{EXAMPLE_FOLDER}/{name}': f'{SOURCE_FOLDER}/{name}' for name in RUNNER_FILES}
_DERIVED_PRODUCER = 'DynaDocs.Tests/coverage/sync_testing_example.py'
_NATIVE_EVIDENCE = 'dydo/agents/workspace/dyd96-portable-wip/native-altcover-evidence'
_TYPESCRIPT_ROOT = 'viewer/src/'
STATECHART_ROOT = 'skills/engineering/statechart/scripts/'
# Vendored upstream scripts: each root's PROVENANCE pins the upstream commit and lists the blob of
# every upstream file in one language; a local file is excluded exactly while its bytes match its line.
_VENDORED = {STATECHART_ROOT: {'language': 'typescript', 'record': 'skills/engineering/statechart/PROVENANCE.md',
                               'upstream': 'pstack/skills/statechart/'},
             'skills/productivity/animatic/scripts/': {'language': 'javascript',
                                                       'record': 'skills/productivity/animatic/PROVENANCE.md',
                                                       'upstream': 'skills/in-progress/animatic/'}}
_SUFFIXES = {'typescript': ('.ts', '.tsx'), 'javascript': ('.js', '.cjs', '.mjs')}
_VENDORED_UPSTREAM = 'vendored-upstream'
_UPSTREAM_BLOBS = re.compile(r'^```upstream-blobs\n(?P<body>.*?)^```$', re.MULTILINE | re.DOTALL)
_UPSTREAM_PIN = re.compile(r'commit `(?P<commit>[0-9a-f]{40})`')
TYPESCRIPT_OUTSIDE_ROOT = 'typescript-outside-viewer-src'
_TEST_RUNNER_IMPORT = re.compile(r'''\bfrom\s+['"](?:vitest|node:test)['"]''')


def typescript_stack(relative):
    """The stack owning a TypeScript path: the statechart runtime's own, else the viewer's."""
    return 'statechart' if relative.startswith(STATECHART_ROOT) else 'viewer'


def git_blob(data):
    return hashlib.sha1(b'blob %d\0' % len(data) + data).hexdigest()


def upstream_blobs(text):
    """PROVENANCE's pin and its per-file upstream blob hashes, keyed by skill-relative path."""
    pin, block = _UPSTREAM_PIN.search(text), _UPSTREAM_BLOBS.search(text)
    if pin is None or block is None:
        raise ValueError('PROVENANCE names no upstream pin or upstream-blobs block')
    blobs = {}
    for line in block['body'].splitlines():
        match = re.fullmatch(r'(?P<blob>[0-9a-f]{40})  (?P<path>scripts/\S+)', line)
        if match is None or match['path'] in blobs:
            raise ValueError(f'Unreadable or duplicate upstream blob line: {line}')
        blobs[match['path']] = match['blob']
    return {'commit': pin['commit'], 'blobs': blobs}


def _upstream_records(root, paths):
    """Each vendored root's record, read when that root holds a file of its language; an unreadable
    record lists no blob, so every file under its root is measured, and names the gap."""
    records, errors = {}, []
    for folder, vendored in _VENDORED.items():
        records[folder] = {'commit': None, 'blobs': {}}
        if not any(path.startswith(folder) and path.endswith(_SUFFIXES[vendored['language']]) for path in paths):
            continue
        try:
            records[folder] = upstream_blobs((Path(root) / vendored['record']).read_text(encoding='utf-8'))
        except (ValueError, OSError) as error:
            errors.append({'path': vendored['record'], 'type': 'upstream-provenance-unreadable',
                           'message': str(error)})
    return records, errors


def _upstream_origin(relative, path, records):
    """The vendored root and upstream identity a file still matches byte for byte, else None."""
    for folder, vendored in _VENDORED.items():
        if relative.startswith(folder) and relative.endswith(_SUFFIXES[vendored['language']]):
            local = 'scripts/' + relative.removeprefix(folder)
            blob = records[folder]['blobs'].get(local)
            if blob is not None and blob == git_blob(path.read_bytes()):
                return folder, {'record': vendored['record'], 'commit': records[folder]['commit'],
                                'path': vendored['upstream'] + local, 'blob': blob}
    return None, None


def _vendored_scope(relative, path, records):
    """A byte-identical vendored script outside TypeScript is recorded with its upstream origin."""
    folder, upstream = _upstream_origin(relative, path, records)
    if upstream is None:
        return None
    return {'path': relative, 'reason': _VENDORED_UPSTREAM, 'origin': {'root': folder, 'upstream': upstream}}


def _manifest_digests(text):
    """Parse the sha256sum manifest that vouches for the retained native evidence."""
    digests = {}
    for line in text.splitlines():
        digest, separator, name = line.partition('  ')
        if not separator or not re.fullmatch(r'[0-9A-Fa-f]{64}', digest):
            raise ValueError('Unreadable native evidence manifest line')
        digests[name.strip()] = digest.lower()
    return digests


def _fixture_exclusion(root, relative, manifest, manifest_path):
    """Exclude a retained fixture only on its own listed membership and matching hash."""
    name = PurePosixPath(relative).relative_to(_NATIVE_EVIDENCE).as_posix()
    try:
        digests = _manifest_digests(manifest_path.read_text(encoding='utf-8'))
    except (ValueError, OSError) as error:
        return None, {'path': relative, 'type': 'fixture-manifest-unreadable',
                      'manifest': manifest, 'message': str(error)}
    if name not in digests:
        return None, {'path': relative, 'type': 'fixture-origin-unlisted', 'manifest': manifest}
    actual = hashlib.sha256((root / relative).read_bytes()).hexdigest()
    if actual != digests[name]:
        return None, {'path': relative, 'type': 'fixture-origin-diverged', 'manifest': manifest,
                      'manifestSha256': digests[name], 'actualSha256': actual}
    return {'path': relative, 'reason': 'native-evidence-fixture',
            'origin': {'manifest': manifest, 'entry': name, 'sha256': actual,
                       'manifestSha256': hashlib.sha256(manifest_path.read_bytes()).hexdigest()}}, None


def _structural_exclusion(root, relative, paths):
    """Return reproducible exclusion evidence, or a gap that denies exclusion."""
    path_set = set(paths)
    if relative in _DERIVED:
        canonical = _DERIVED[relative]
        required = (canonical, _DERIVED_PRODUCER)
        missing = [path for path in required if path not in path_set or not (root / path).is_file()]
        if missing:
            return None, {'path': relative, 'type': 'derived-copy-origin-missing',
                          'missing': sorted(set(missing))}
        source_digest = hashlib.sha256((root / canonical).read_bytes()).hexdigest()
        if (root / relative).read_bytes() != (root / canonical).read_bytes():
            return None, {'path': relative, 'type': 'derived-copy-diverged',
                          'source': canonical, 'canonicalSourceSha256': source_digest}
        return {'path': relative, 'reason': 'derived-copy',
                'origin': {'source': canonical,
                           'canonicalSourceSha256': source_digest,
                           'producer': _DERIVED_PRODUCER}}, None
    prefix = PurePosixPath(_NATIVE_EVIDENCE)
    candidate = PurePosixPath(relative)
    if candidate != prefix and prefix in candidate.parents:
        manifest = f'{_NATIVE_EVIDENCE}/SHA256SUMS'
        manifest_path = root / manifest
        if manifest not in path_set or not manifest_path.is_file():
            return None, {'path': relative, 'type': 'fixture-origin-missing', 'manifest': manifest}
        return _fixture_exclusion(root, relative, manifest, manifest_path)
    return None, None


def _typescript_scope(relative, path, records):
    """The viewer's application source and the statechart runtime's dydo-written or adapted files are
    the TypeScript the gates measure. The viewer's Playwright specs, fixtures and tool configs, and the
    statechart files still byte-identical to their pinned upstream blob, are recorded, never dropped."""
    if relative.startswith(_TYPESCRIPT_ROOT):
        return None
    if not relative.startswith(STATECHART_ROOT):
        return {'path': relative, 'reason': TYPESCRIPT_OUTSIDE_ROOT,
                'origin': {'root': _TYPESCRIPT_ROOT, 'gap': 'dydo/guides/testing-strategy.md', 'issue': 'DYD-276'}}
    _folder, upstream = _upstream_origin(relative, path, records)
    if upstream is None:
        return None
    return {'path': relative, 'reason': TYPESCRIPT_OUTSIDE_ROOT,
            'origin': {'root': STATECHART_ROOT, 'gap': 'dydo/guides/testing-strategy.md', 'issue': 'DYD-590',
                       'upstream': upstream}}


def _discovered_test_files(paths, discovery):
    test_files = {row['file'] for row in discovery}
    if not test_files <= set(paths):
        raise ValueError('Missing discovered test source in Git inventory')
    identities = [row['id'] for row in discovery]
    if len(identities) != len(set(identities)):
        raise ValueError('Ambiguous discovered test case identity')
    return test_files


def _source_row(root, relative, path, existing, projects, test_files):
    language = language_of(path)
    if language is None:
        return None, None, []
    exclusion, exclusion_error = _structural_exclusion(root, relative, existing)
    if exclusion:
        return None, exclusion, []
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    role, owners, role_error = _role(relative, language, projects, test_files)
    text = path.read_text(encoding='utf-8-sig', errors='replace')
    executable = bool(text.strip()) and not (language == 'cs' and not any(
        marker in text for marker in ('=>', '{ get', ' return ', ' if', ' for', ' while', ' throw ', 'Console.', 'await ')))
    source = {'path': relative, 'sha256': digest, 'language': language, 'role': role,
              'projects': [owner['path'] for owner in owners], 'executable': executable}
    if language == 'typescript' and role == 'target' and _TEST_RUNNER_IMPORT.search(text):
        # Only the runner can load a module importing it, so it is test harness, as a C# test
        # project's helpers are; it cannot be named as another module's test file.
        source.update(role='test', nativeTest=False)
    return source, None, [error for error in (exclusion_error, role_error) if error]


def _source_rows(root, existing, projects, test_files):
    records, errors = _upstream_records(root, existing)
    sources, excluded = [], []
    for relative, path in checked_paths(root, existing):
        scope = (_typescript_scope(relative, path, records) if language_of(path) == 'typescript'
                 else _vendored_scope(relative, path, records))
        if scope:
            excluded.append(scope)
            continue
        source, exclusion, row_errors = _source_row(
            root, relative, path, existing, projects, test_files)
        if source:
            sources.append(source)
        if exclusion:
            excluded.append(exclusion)
        errors.extend(row_errors)
    return sources, excluded, errors


def assemble_inventory(root, paths, projects, discovery, deleted=frozenset()):
    test_files = _discovered_test_files(paths, discovery)
    existing = [path for path in paths if path not in deleted]
    sources, excluded, errors = _source_rows(root, existing, projects, test_files)
    files = build_file_rows(root, paths, deleted)
    return {'schema': 1, 'candidate': {'sourceFingerprint': source_fingerprint(files)},
            'files': files, 'sources': sorted(sources, key=lambda row: row['path']),
            'excluded': excluded,
            'projects': [{'path': row['path'], 'compile': row['compile'],
                          'testProject': row['test'], 'assembly': row.get('assembly')} for row in projects],
            'errors': errors}


def _dependency_graph(edges):
    graph = {}
    for edge in edges:
        if not isinstance(edge, (list, tuple)) or len(edge) != 2 or not all(isinstance(item, str) and item for item in edge):
            raise ValueError('Invalid dependency edge')
        source, target = edge
        graph.setdefault(source, set()).add(target)
        graph.setdefault(target, set())
    return graph


def _finishing_order(graph):
    pending, visited, order = set(graph), set(), []
    while pending:
        stack = [(min(pending), False)]
        while stack:
            node, expanded = stack.pop()
            if expanded:
                order.append(node)
            elif node not in visited:
                visited.add(node)
                pending.discard(node)
                stack.append((node, True))
                stack.extend((child, False) for child in sorted(graph[node], reverse=True) if child not in visited)
    return order


def _reverse_graph(graph):
    reverse = {node: set() for node in graph}
    for source, targets in graph.items():
        for target in targets:
            reverse[target].add(source)
    return reverse


def _dependency_component(node, remaining, reverse):
    component, stack = set(), [node]
    while stack:
        current = stack.pop()
        if current in remaining:
            remaining.remove(current)
            component.add(current)
            stack.extend(reverse[current])
    return component


def dependency_cycles(edges):
    """Strongly connected components; no arbitrary DFS depth or traversal omission."""
    graph = _dependency_graph(edges)
    order = _finishing_order(graph)
    reverse = _reverse_graph(graph)
    remaining, cycles = set(graph), []
    for node in reversed(order):
        if node not in remaining:
            continue
        component = _dependency_component(node, remaining, reverse)
        if len(component) > 1 or node in graph[node]:
            cycles.append(sorted(component))
    return sorted(cycles)
