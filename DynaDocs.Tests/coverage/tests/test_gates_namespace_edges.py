"""The namespace edges `csharp-source` derives, from the real GateMetrics producer over a compiled fixture.

Spec: dydo/reference/coverage-tools-statics.md, the paragraph on `GateMetrics.NamespaceDependencies`: every
identifier outside a `using` directive whose symbol is a type, method, property, field or event links the
enclosing namespace to the symbol's containing namespace, keeping only edges whose two namespaces both
declare a type in that project's maintained trees. The producer and the fixture builds are
gatemetrics_fixtures' (DYD-3403): hermetic dotnet children, a cleared NuGet config, no download. Linux only."""
import json
import sys
import unittest

import gatemetrics_fixtures as fixtures


def edges(name, sources):
    """The `--project` namespace edges of a fixture project compiling `sources`."""
    root = fixtures.project_root(name)
    project = fixtures.write_project(root, sources=sources)
    fixtures.build(project)
    result = fixtures.run('--project', project, '--root', root)
    if result.returncode:
        raise AssertionError(result.stderr)
    return sorted(json.loads(result.stdout)['namespace_edges'])


@unittest.skipUnless(sys.platform.startswith('linux'), 'the producer rows run on Linux only (16 Dec ruling)')
class NamespaceEdgeTests(unittest.TestCase):
    def test_qualified_references_link_the_enclosing_namespace_to_the_symbols(self):
        """Job: contract: coverage-tools-statics.md, a type, method, property, field or event a namespace
        references links that namespace to the symbol's containing namespace; each kind below is the only
        reference behind its edge, since `using static` names its type inside a using directive"""
        found = edges('qualified', {'Source.cs': '''
namespace Alpha { using static Gamma.Three; public class One { public Beta.Two Field; public int Read() => Count; } }
namespace Beta { using static Delta.Four; public class Two { public void Call() => Run(); } }
namespace Gamma { public static class Three { public static int Count { get; } } }
namespace Delta { using static Epsilon.Six; using static Zeta.Seven;
                  public static class Four { public static void Run() { } }
                  public class Five { public void Hook() { Done += null; } public int Peek() => Limit; } }
namespace Epsilon { public static class Six { public static event System.Action Done; } }
namespace Zeta { public static class Seven { public static int Limit; } }
'''})

        self.assertEqual([['Alpha', 'Beta'], ['Alpha', 'Gamma'], ['Beta', 'Delta'], ['Delta', 'Epsilon'],
                          ['Delta', 'Zeta']], found)

    def test_a_using_directive_alone_is_no_edge(self):
        """Job: contract: coverage-tools-statics.md, only identifiers outside a using directive count, so
        namespaces whose using directives name each other's types have no edge"""
        found = edges('using', {'Source.cs': 'namespace Alpha { using Other = Beta.Two; public class One { } }\n'
                                             'namespace Beta { using static Alpha.One; public class Two { } }\n'})

        self.assertEqual([], found)

    def test_a_namespace_the_project_does_not_declare_a_type_in_is_no_edge(self):
        """Job: contract: coverage-tools-statics.md, an edge is kept only when both namespaces declare a type
        in the project's maintained trees, so a framework namespace is never an end"""
        found = edges('framework', {'Source.cs': 'namespace Alpha { public class One {\n'
                                                 '  public string Text() => System.String.Empty;\n'
                                                 '  public void Log() => System.Console.WriteLine(); } }\n'})

        self.assertEqual([], found)

    def test_a_base_type_reference_belongs_to_the_declaring_namespace(self):
        """Job: trap: GateMetrics.NamespaceDependencies, a reference in a type declaration was attributed to
        the wrong namespace instead of the one declaring the type"""
        found = edges('declaration', {'Source.cs': 'namespace Root { public class Parent { } }\n'
                                                   'namespace Root.Child { public class Child : Root.Parent { } }\n'})

        self.assertEqual([['Root.Child', 'Root']], found)


if __name__ == '__main__':
    unittest.main()
