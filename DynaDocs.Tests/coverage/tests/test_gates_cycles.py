"""The one cycle judgment the `dotnet`, `python` and JavaScript dependency collectors share, and the C#
source metrics it rides with, over a scratch repository.

Spec: dydo/reference/coverage-tools-statics.md (Static collectors: `csharp-source`, `python-dependencies`,
`javascript-dependencies`, and the paragraph on `gate_inventory.dependency_cycles`);
dydo/guides/testing-facade.md (cognitive complexity at most 20, at most seven parameters outside
constructors). The `dotnet` and `node` the collectors start are stand-ins replaying the producer's and
dependency-cruiser's JSON; the real producer's edges are tested in test_gates_namespace_edges.py."""
import json
import unittest

from gates_fixtures import SHELL_STAND_INS, Case

SOURCE = 'DynaDocs.Tests/coverage/'


class PythonModuleCycleTests(Case):
    def collect(self, modules):
        repository = self.repository()
        for name, text in modules.items():
            repository.write(SOURCE + name + '.py', text)
        return repository.collect('python', 'python-dependencies')

    def test_each_strongly_connected_component_is_one_cycle_with_all_its_members(self):
        """Job: contract: coverage-tools-statics.md, each strongly connected component of more than one
        member, and each self-edge, is a single module-cycle finding carrying its whole component as
        sorted members; a module that only reaches a cycle is not in it"""
        judged = self.collect({'c_one': 'import c_two\n', 'c_two': 'import c_three\n', 'c_three': 'import c_one\n',
                               'self_loop': 'import self_loop\n', 'reader': 'import c_one\n', 'leaf': 'X = 1\n'})

        self.assertEqual([{'gate': 'module-cycle', 'members': [SOURCE + 'c_one.py', SOURCE + 'c_three.py', SOURCE + 'c_two.py']},
                          {'gate': 'module-cycle', 'members': [SOURCE + 'self_loop.py']}],
                         judged['python-dependencies']['findings'])
        self.assertEqual(1, judged.exit)

    def test_a_cycle_longer_than_any_search_depth_is_still_one_finding(self):
        """Job: contract: coverage-tools-statics.md, the components replace a bounded search, so no traversal
        depth can omit a cycle"""
        size = 120
        judged = self.collect({f'm{index:03d}': f'import m{(index + 1) % size:03d}\n' for index in range(size)})

        [finding] = judged['python-dependencies']['findings']
        self.assertEqual(size, len(finding['members']))

    def test_an_acyclic_graph_passes(self):
        """Job: contract: coverage-tools-statics.md, only a component of more than one member or a self-edge
        is a cycle"""
        judged = self.collect({'top': 'import middle\nimport bottom\n', 'middle': 'import bottom\n', 'bottom': 'X = 1\n'})

        self.assertEqual('pass', judged['python-dependencies']['status'])
        self.assertEqual(3, len(judged['python-dependencies']['facts']['edges']))

    def test_a_dynamic_import_is_a_gap_not_a_finding(self):
        """Job: contract: coverage-tools-statics.md, a dynamic __import__, import_module or
        spec_from_file_location call is a gap, not a finding"""
        judged = self.collect({'loader': 'import importlib\nfrom importlib import util\n'
                                         'importlib.import_module("a")\n__import__("b")\n'
                                         'util.spec_from_file_location("c", "c.py")\n'})

        self.assertEqual([], judged['python-dependencies']['findings'])
        self.assertEqual(['import_module', '__import__', 'spec_from_file_location'],
                         [error['call'] for error in judged['python-dependencies']['errors']])
        self.assertEqual(2, judged.exit)


PRODUCER = '''import json
facts = json.loads({facts!r})
args = sys.argv[1:]
if args[0] == "build":
    raise SystemExit({build})
project = args[args.index("--project") + 1].replace("\\\\", "/")
root = args[args.index("--root") + 1].replace("\\\\", "/")
relative = project[len(root):].lstrip("/")
if relative not in facts:
    sys.stderr.write("rejected " + relative)
    raise SystemExit(2)
print(json.dumps({{"has_compilation": True, "project": relative, **facts[relative]}}))
'''


def method(name, cognitive=1, parameters=0, constructor=False):
    return {'id': name, 'line': 3, 'cognitive': cognitive, 'parameters': parameters, 'constructor': constructor}


@SHELL_STAND_INS
class CSharpSourceTests(Case):
    def collect(self, facts, projects, build=0):
        repository = self.repository()
        repository.write('placeholder.txt', 'x\n')
        repository.program('dotnet', PRODUCER.format(facts=json.dumps(facts), build=build))
        rows = [{'path': path, 'test': False, 'compile': [], 'assembly': None} for path in projects]
        return repository.collect('dotnet', 'csharp-source', projects=rows)

    def test_namespace_edges_are_pooled_across_projects_before_cycles_are_found(self):
        """Job: contract: coverage-tools-statics.md, the dotnet edges are pooled across every project before
        the components are computed, so a namespace cycle closing through a second project is one
        namespace-cycle finding"""
        judged = self.collect({'A/A.csproj': {'files': [], 'namespace_edges': [['Alpha', 'Beta']]},
                               'B/B.csproj': {'files': [], 'namespace_edges': [['Beta', 'Alpha']]}},
                              ['A/A.csproj', 'B/B.csproj'])

        self.assertEqual([{'gate': 'namespace-cycle', 'members': ['Alpha', 'Beta']}],
                         judged['csharp-source']['findings'])

    def test_cognitive_complexity_over_20_and_parameters_over_seven_outside_constructors_are_findings(self):
        """Job: contract: testing-facade.md, cognitive complexity at most 20 and at most seven parameters
        outside constructors: 21 and a non-constructor's 8 fail, 20, 7 and a constructor's 8 pass"""
        methods = [method('Over', cognitive=21), method('Edge', cognitive=20, parameters=7),
                   method('Wide', parameters=8), method('.ctor', parameters=8, constructor=True)]
        judged = self.collect({'A/A.csproj': {'files': [{'path': 'A/A.cs', 'methods': methods}],
                                              'namespace_edges': []}}, ['A/A.csproj'])

        self.assertEqual([('Over', 'cognitive', 21, 20), ('Wide', 'parameters', 8, 7)],
                         [(row['member'], row['gate'], row['actual'], row['threshold'])
                          for row in judged['csharp-source']['findings']])

    def test_a_project_the_producer_rejects_is_a_gap_beside_the_measured_ones(self):
        """Job: trap: csharp-source, one project the producer rejected hid the measurement of every other
        project"""
        judged = self.collect({'A/A.csproj': {'files': [{'path': 'A/A.cs', 'methods': [method('Over', cognitive=30)]}],
                                              'namespace_edges': []}}, ['A/A.csproj', 'Bad/Bad.csproj'])

        self.assertEqual(['Bad/Bad.csproj'], [row['path'] for row in judged['csharp-source']['errors']])
        self.assertEqual(['cognitive'], judged.gates('csharp-source'))

    def test_a_producer_that_does_not_build_measures_nothing(self):
        """Job: contract: coverage-tools-statics.md, csharp-source is a real Roslyn compilation by the
        GateMetrics producer, so a producer build failure is a gap"""
        judged = self.collect({}, ['A/A.csproj'], build=1)

        self.assertEqual(['Measurement producer build failed'], judged.messages('csharp-source'))
        self.assertEqual(2, judged.exit)


CRUISER = '''import json
graph = json.loads({graph!r})
paths = [arg for arg in sys.argv[1:] if arg.endswith(".mjs")]
print(json.dumps({{"modules": [{{"source": path, "dependencies": graph.get(path, [])}} for path in paths]}}))
'''


def depends(resolved, **extra):
    return {'resolved': resolved, 'moduleSystem': 'es6', **extra}


@SHELL_STAND_INS
class JavaScriptModuleCycleTests(Case):
    def collect(self, graph):
        repository = self.repository()
        for path in graph:
            repository.write(path, 'export const value = 1;\n')
        repository.program('node', CRUISER.format(graph=json.dumps(graph)))
        return repository.collect('node', 'javascript-dependencies')

    def test_resolved_edges_between_maintained_files_form_the_module_cycles(self):
        """Job: contract: coverage-tools-statics.md, javascript-dependencies keeps dependency-cruiser's
        resolved edges between two maintained files and finds their cycles; an edge into a third-party
        module is not one"""
        judged = self.collect({'lib/a.mjs': [depends('lib/b.mjs'), depends('node_modules/x/index.js')],
                               'lib/b.mjs': [depends('lib/a.mjs')], 'lib/c.mjs': [depends('lib/a.mjs')]})

        self.assertEqual([{'gate': 'module-cycle', 'members': ['lib/a.mjs', 'lib/b.mjs']}],
                         judged['javascript-dependencies']['findings'])
        self.assertEqual({('lib/a.mjs', 'lib/b.mjs'), ('lib/b.mjs', 'lib/a.mjs'), ('lib/c.mjs', 'lib/a.mjs')},
                         {tuple(edge) for edge in judged['javascript-dependencies']['facts']['edges']})

    def test_an_unresolved_import_is_named(self):
        """Job: contract: coverage-tools-statics.md, dependency-cruiser over the maintained set reports
        unresolved imports: the row does not pass and names the importing module and the import"""
        judged = self.collect({'lib/a.mjs': [depends('./missing.mjs', couldNotResolve=True)]})

        row = judged['javascript-dependencies']
        self.assertNotEqual('pass', row['status'])
        named = [(item['path'], item['dependency']['resolved']) for item in row['findings'] + row['errors']
                 if 'dependency' in item]
        self.assertIn(('lib/a.mjs', './missing.mjs'), named)


if __name__ == '__main__':
    unittest.main()
