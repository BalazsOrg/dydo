"""The `projects` and `source-inventory` collectors every static row runs, over a scratch repository.

Spec: dydo/reference/coverage-tools-statics.md (Static collectors: `projects`, `source-inventory`, the
`viewer`/`statechart` TypeScript split); dydo/guides/testing-measurements.md (the viewer's TypeScript outside
`viewer/src/`, the statechart runtime's byte-identical upstream TypeScript, the vendored `animatic`
scripts); dydo/guides/testing-facade.md (the derived copy of the canonical runner). Expected values are
the spec's. The `dotnet` the `projects` rows start is a stand-in answering restore and evaluation."""
import json
import unittest

from gates_fixtures import SHELL_STAND_INS, Case, git_blob, provenance
from platform_fixtures import REPOSITORY

ANIMATIC = 'skills/productivity/animatic/scripts/'
ANIMATIC_RECORD = 'skills/productivity/animatic/PROVENANCE.md'
STATECHART = 'skills/engineering/statechart/scripts/'
STATECHART_RECORD = 'skills/engineering/statechart/PROVENANCE.md'
PIN = 'a' * 40
GAP = 'typescript-outside-viewer-src'


def excluded(judged):
    return {row['path']: row for row in judged['source-inventory']['facts']['excluded']}


def measured(judged):
    return {row['path']: row['language'] for row in judged['source-inventory']['facts']['sources']}


class VendoredUpstreamTests(Case):
    UPSTREAM = {'animatic.mjs': 'import { frame } from "./frames.mjs";\nframe();\n',
                'frames.mjs': 'export const frame = () => 1;\n'}

    def animatic(self, scripts):
        repository = self.repository()
        for name, text in scripts.items():
            repository.write(ANIMATIC + name, text)
        repository.write(ANIMATIC_RECORD, provenance(PIN, {
            'scripts/' + name: git_blob(text.encode()) for name, text in self.UPSTREAM.items()}))
        return repository.collect('node', 'source-inventory')

    def test_a_byte_identical_animatic_script_is_excluded_with_its_record_commit_path_and_blob(self):
        """Job: contract: testing-measurements.md, a vendored animatic script still byte-identical to its
        PROVENANCE line is excluded as vendored-upstream, its origin naming the record, commit, upstream
        path and blob"""
        judged = self.animatic(self.UPSTREAM)

        self.assertEqual({}, measured(judged))
        self.assertEqual({'path': ANIMATIC + 'frames.mjs', 'reason': 'vendored-upstream',
                          'origin': {'root': ANIMATIC, 'upstream': {
                              'record': ANIMATIC_RECORD, 'commit': PIN,
                              'path': 'skills/in-progress/animatic/scripts/frames.mjs',
                              'blob': git_blob(self.UPSTREAM['frames.mjs'].encode())}}},
                         excluded(judged)[ANIMATIC + 'frames.mjs'])

    def test_a_changed_or_unlisted_animatic_script_is_a_measured_javascript_target(self):
        """Job: contract: testing-measurements.md, the moment a vendored script's bytes change, or a script
        with no line appears, it is a measured JavaScript target"""
        judged = self.animatic({**self.UPSTREAM, 'frames.mjs': self.UPSTREAM['frames.mjs'] + '// local\n',
                                'extra.mjs': 'export const extra = 1;\n'})

        self.assertEqual({ANIMATIC + 'frames.mjs': 'javascript', ANIMATIC + 'extra.mjs': 'javascript'},
                         measured(judged))
        self.assertEqual([ANIMATIC + 'animatic.mjs'], list(excluded(judged)))
        self.assertEqual('pass', judged['source-inventory']['status'])

    def test_the_committed_animatic_record_excludes_only_the_unmodified_frame_generator(self):
        """Job: trap: DR 048 vendored exclusion, a record whose lines name no checked-out script excludes
        nothing, and one re-pinned to dydo's own bytes hides the adapted CLI from every gate"""
        repository = self.repository()
        record = (REPOSITORY / ANIMATIC_RECORD).read_text(encoding='utf-8')
        repository.write(ANIMATIC_RECORD, record)
        scripts = sorted(path for path in (REPOSITORY / ANIMATIC).rglob('*') if path.is_file())
        for path in scripts:
            (repository.root / path.relative_to(REPOSITORY)).parent.mkdir(parents=True, exist_ok=True)
            (repository.root / path.relative_to(REPOSITORY)).write_bytes(path.read_bytes())

        judged = repository.collect('node', 'source-inventory')

        self.assertEqual({ANIMATIC + 'frames.mjs': 'vendored-upstream'},
                         {path: row['reason'] for path, row in excluded(judged).items()})
        adapted = {path.relative_to(REPOSITORY).as_posix() for path in scripts} - {ANIMATIC + 'frames.mjs'}
        self.assertIn(ANIMATIC + 'animatic.mjs', adapted)
        self.assertEqual(dict.fromkeys(adapted, 'javascript'), measured(judged))


class TypeScriptScopeTests(Case):
    def test_viewer_typescript_outside_its_src_is_recorded_under_dyd_276(self):
        """Job: contract: testing-measurements.md, the viewer's e2e specs, fixtures and root configs are
        listed in excluded with the reason typescript-outside-viewer-src, while viewer/src is measured"""
        repository = self.repository()
        for path in ('viewer/e2e/home.spec.ts', 'viewer/vite.config.ts', 'viewer/src/app.ts'):
            repository.write(path, 'export const value = 1;\n')

        judged = repository.collect('viewer', 'source-inventory')

        self.assertEqual({'viewer/src/app.ts': 'typescript'}, measured(judged))
        self.assertEqual({'viewer/e2e/home.spec.ts': GAP, 'viewer/vite.config.ts': GAP},
                         {path: row['reason'] for path, row in excluded(judged).items()})

    def test_statechart_typescript_byte_identical_to_upstream_is_recorded_with_its_upstream(self):
        """Job: contract: testing-measurements.md, statechart TypeScript still byte-identical to its pinned
        upstream file is excluded as typescript-outside-viewer-src, its origin carrying the upstream commit,
        path and blob; changed bytes make it a measured target"""
        repository = self.repository()
        upstream = {'ir.ts': 'export const ir = 1;\n', 'run.ts': 'export const run = 1;\n'}
        repository.write(STATECHART_RECORD, provenance(PIN, {
            'scripts/' + name: git_blob(text.encode()) for name, text in upstream.items()}))
        repository.write(STATECHART + 'ir.ts', upstream['ir.ts'])
        repository.write(STATECHART + 'run.ts', upstream['run.ts'] + '// adapted\n')

        judged = repository.collect('statechart', 'source-inventory')

        self.assertEqual({STATECHART + 'run.ts': 'typescript'}, measured(judged))
        row = excluded(judged)[STATECHART + 'ir.ts']
        self.assertEqual(GAP, row['reason'])
        self.assertEqual({'record': STATECHART_RECORD, 'commit': PIN, 'path': 'pstack/skills/statechart/scripts/ir.ts',
                          'blob': git_blob(upstream['ir.ts'].encode())}, row['origin']['upstream'])

    def test_statechart_javascript_beside_its_upstream_typescript_stays_measured(self):
        """Job: trap: gate_inventory exclusion, generalising the upstream rule to every language dropped the
        statechart package's own JavaScript, such as its corpus views, from measurement"""
        repository = self.repository()
        repository.write(STATECHART_RECORD, provenance(PIN, {
            'scripts/ir.ts': git_blob(b'export const ir = 1;\n'),
            'scripts/test/corpus/Login/view.mjs': git_blob(b'export const view = 1;\n')}))
        repository.write(STATECHART + 'ir.ts', 'export const ir = 1;\n')
        repository.write(STATECHART + 'test/corpus/Login/view.mjs', 'export const view = 1;\n')

        judged = repository.collect('statechart', 'source-inventory')

        self.assertEqual({STATECHART + 'test/corpus/Login/view.mjs': 'javascript'}, measured(judged))

    @SHELL_STAND_INS
    def test_each_typescript_row_judges_its_own_half_and_finds_its_type_only_cycle(self):
        """Job: contract: coverage-tools-statics.md, a TypeScript path under the statechart scripts belongs to
        statechart and every other one to viewer, and each row's dependency-cruiser runs with
        --ts-pre-compilation-deps, so a cycle made only of type imports is a module-cycle"""
        repository = self.repository()
        pairs = {'viewer': ['viewer/src/app.ts', 'viewer/src/model.ts'],
                 'statechart': [STATECHART + 'machine.ts', STATECHART + 'types.ts']}
        for path in [*pairs['viewer'], *pairs['statechart'], 'tools/other.ts']:
            repository.write(path, 'export type Value = number;\n')
        repository.write('viewer/vite.config.ts', 'export default {};\n')
        args = repository.scratch.path / 'node-args.jsonl'
        # The cruiser stand-in: without the flag a type-only import is erased, as tsc erases it.
        repository.program('node', f'import json\npairs = json.loads({json.dumps(json.dumps(list(pairs.values())))})\n'
                           f'with open({str(args)!r}, "a") as f: f.write(json.dumps(sys.argv[1:]) + "\\n")\n'
                           'keep = "--ts-pre-compilation-deps" in sys.argv\n'
                           'other = {a: b for x, y in pairs for a, b in ((x, y), (y, x))}\n'
                           'paths = [arg for arg in sys.argv[1:] if arg.endswith(".ts")]\n'
                           'print(json.dumps({"modules": [{"source": path, "dependencies": [\n'
                           '    {"resolved": other[path], "moduleSystem": "es6", "dependencyTypes": ["type-only"]}]\n'
                           '    if keep and other.get(path) in paths else []} for path in paths]}))\n')

        verdicts = {stack: repository.collect(stack, 'typescript-dependencies') for stack in ('viewer', 'statechart')}

        calls = [json.loads(line) for line in args.read_text(encoding='utf-8').splitlines()]
        # tools/other.ts is outside viewer/src, so neither row judges it (DYD-276's gap).
        self.assertEqual([pairs['viewer']] * 2 + [pairs['statechart']] * 2,
                         [sorted(arg for arg in call if arg.endswith('.ts')) for call in calls])
        for stack, judged in verdicts.items():
            self.assertEqual(([{'gate': 'module-cycle', 'members': pairs[stack]}], 1),
                             (judged['typescript-dependencies']['findings'], judged.exit))


class DerivedCopyTests(Case):
    RUNNER = 'DynaDocs.Tests/coverage/code_check_rows.py'
    PRODUCER = 'DynaDocs.Tests/coverage/sync_testing_example.py'
    PRODUCER_TEST = 'DynaDocs.Tests/coverage/tests/test_sync_testing_example.py'
    COPY = 'dydo/reference/code-check-example/code_check_rows.py'
    # Every prerequisite testing-facade.md names is present in the baseline. A row for a missing producer's
    # test waits on DYD-3477, which decides whether the code or that sentence changes.
    BASELINE = {RUNNER: 'print("runner")\n', PRODUCER: 'print("sync")\n',
                PRODUCER_TEST: 'import unittest\n\n\nclass SyncTests(unittest.TestCase):\n'
                               '    def test_sync(self):\n        pass\n',
                COPY: 'print("runner")\n'}

    def inventory(self, **changes):
        repository = self.repository()
        for path, text in {**self.BASELINE, **changes}.items():
            if text is not None:
                repository.write(path, text)
        return repository.collect('python', 'source-inventory')

    def test_the_byte_identical_derived_copy_is_excluded_with_its_canonical_origin(self):
        """Job: contract: testing-facade.md, the derived copy is excluded from the source inventory while
        the canonical runner, the producer and the producer's test are present and the bytes match"""
        judged = self.inventory()

        self.assertNotIn(self.COPY, measured(judged))
        self.assertEqual('derived-copy', excluded(judged)[self.COPY]['reason'])
        self.assertEqual(self.RUNNER, excluded(judged)[self.COPY]['origin']['source'])
        self.assertEqual('pass', judged['source-inventory']['status'])

    def test_a_diverged_copy_or_a_missing_runner_or_producer_is_refused_exclusion_and_named(self):
        """Job: contract: testing-facade.md, the static gate refuses to exclude the derived copy unless the
        canonical runner and the producer are present and the bytes match: each missing prerequisite alone
        keeps the copy measured and is a gap"""
        for name, changes, gap in (('diverged', {self.COPY: 'print("edited")\n'}, 'derived-copy-diverged'),
                                   ('no runner', {self.RUNNER: None}, 'derived-copy-origin-missing'),
                                   ('no producer', {self.PRODUCER: None}, 'derived-copy-origin-missing')):
            with self.subTest(name):
                judged = self.inventory(**changes)

                self.assertEqual('python', measured(judged)[self.COPY])
                self.assertEqual([gap], [row['type'] for row in judged['source-inventory']['errors']])
                self.assertEqual(2, judged.exit)


DOTNET = '''import json, os
projects = json.loads({projects!r})
args = sys.argv[1:]
name = os.path.basename(args[1])
row = projects[name]
if args[0] == "restore":
    raise SystemExit(row.get("restore", 0))
# Answer only the evaluation the spec documents: the two items and the two properties, nothing less.
if args[0] != "msbuild" or "-getItem:Compile,PackageReference" not in args or "-getProperty:IsTestProject,TargetPath" not in args:
    sys.stderr.write("undocumented evaluation request: " + " ".join(args))
    raise SystemExit(9)
folder = os.path.join(os.getcwd(), os.path.dirname(args[1]))
print(json.dumps({{"Items": {{"Compile": [{{"FullPath": os.path.join(folder, path)}} for path in row["compile"]],
                            "PackageReference": [{{"Identity": item}} for item in row.get("packages", [])]}},
                  "Properties": {{"IsTestProject": row.get("test", ""), "TargetPath": os.path.join(folder, "bin/" + name + ".dll")}}}}))
'''


@SHELL_STAND_INS
class ProjectEvaluationTests(Case):
    def evaluate(self, projects, sources):
        repository = self.repository()
        for name in projects:
            repository.write(f'{name[:-7]}/{name}', '<Project />\n')
        for path in sources:
            repository.write(path, 'namespace N { class C { int F() { return 1; } } }\n')
        repository.program('dotnet', DOTNET.format(projects=json.dumps(projects)))
        return repository.collect('dotnet', 'projects', 'source-inventory')

    def test_each_project_is_evaluated_for_its_compile_items_test_role_and_assembly(self):
        """Job: contract: coverage-tools-statics.md, projects restores each .csproj and evaluates Compile,
        PackageReference, IsTestProject and TargetPath; the inventory takes each C# file's role from the
        project that compiles it"""
        judged = self.evaluate({'App.csproj': {'compile': ['App.cs']},
                                'Spec.csproj': {'compile': ['Spec.cs'], 'test': 'true',
                                                'packages': ['Microsoft.NET.Test.Sdk']}},
                               ['App/App.cs', 'Spec/Spec.cs'])

        self.assertEqual('pass', judged['projects']['status'])
        self.assertEqual([('App/App.csproj', ['App/App.cs'], False, 'App/bin/App.csproj.dll'),
                          ('Spec/Spec.csproj', ['Spec/Spec.cs'], True, 'Spec/bin/Spec.csproj.dll')],
                         [(row['path'], row['compile'], row['test'], row['assembly'])
                          for row in judged['projects']['facts']['projects']])
        self.assertEqual({'App/App.cs': 'target', 'Spec/Spec.cs': 'test'},
                         {row['path']: row['role'] for row in judged['source-inventory']['facts']['sources']})

    def test_a_project_that_cannot_be_evaluated_truthfully_is_a_gap_not_dropped(self):
        """Job: contract: coverage-tools-statics.md, a project whose restore fails, whose Compile items
        repeat, or whose test SDK lacks the test role is named as a gap beside the evaluated ones"""
        judged = self.evaluate({'Good.csproj': {'compile': ['Good.cs']},
                                'Broken.csproj': {'compile': [], 'restore': 1},
                                'Twice.csproj': {'compile': ['Twice.cs', 'Twice.cs']},
                                'Untested.csproj': {'compile': ['Untested.cs'], 'packages': ['Microsoft.NET.Test.Sdk']}},
                               ['Good/Good.cs', 'Twice/Twice.cs', 'Untested/Untested.cs'])

        self.assertEqual(['Good/Good.csproj'], [row['path'] for row in judged['projects']['facts']['projects']])
        self.assertEqual(['Broken/Broken.csproj', 'Twice/Twice.csproj', 'Untested/Untested.csproj'],
                         sorted(row['path'] for row in judged['projects']['errors']))
        self.assertEqual(2, judged.exit)

    def test_a_c_sharp_file_no_project_compiles_is_an_inventory_gap(self):
        """Job: contract: coverage-tools-statics.md, source-inventory classifies every maintained file, so a
        C# file outside every evaluated Compile item is a gap rather than an unjudged target"""
        judged = self.evaluate({'App.csproj': {'compile': ['App.cs']}}, ['App/App.cs', 'Loose/Loose.cs'])

        self.assertEqual([{'path': 'Loose/Loose.cs', 'type': 'missing-evaluated-compile'}],
                         judged['source-inventory']['errors'])

    def test_a_repository_with_no_evaluated_project_is_a_gap(self):
        """Job: contract: coverage-tools-statics.md, projects runs in every static row, and a row with no
        evaluated C# project has measured nothing"""
        judged = self.evaluate({'Broken.csproj': {'compile': [], 'restore': 1}}, [])

        self.assertIn('No evaluated C# projects', judged.messages('projects'))


if __name__ == '__main__':
    unittest.main()
