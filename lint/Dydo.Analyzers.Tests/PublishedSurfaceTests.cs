using Dytest.TestTags;
using Microsoft.CodeAnalysis;

namespace Dydo.Analyzers.Tests;

public sealed class PublishedSurfaceTests
{
    private const string Doc = "/// <summary>Reads the value.</summary>";

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DR 074 §6 - a doc comment is allowed on an externally visible member of a packable project")]
    [Trait("Job", "contract: DR 074 §6 - a doc comment is allowed on an externally visible member of a packable project")]
    [InlineData("{0}\npublic class C { }")]
    [InlineData("public class C {\n{0}\npublic void M() { }\n}")]
    [InlineData("public class C {\n{0}\nprotected void M() { }\n}")]
    [InlineData("public class C {\n{0}\nprotected internal void M() { }\n}")]
    [InlineData("public class C {\n{0}\npublic int P { get; set; }\n}")]
    [InlineData("public class C {\n{0}\npublic int A, B;\n}")]
    [InlineData("public class C {\n{0}\npublic event System.Action E;\n}")]
    [InlineData("public class C {\n{0}\npublic C() { }\n}")]
    [InlineData("public class C {\n{0}\npublic static C operator +(C a, C b) => a;\n}")]
    [InlineData("public class C {\n{0}\npublic int this[int i] => i;\n}")]
    [InlineData("public class C {\n{0}\npublic class Nested { }\n}")]
    [InlineData("public enum E {\n{0}\nOne\n}")]
    [InlineData("public interface I {\n{0}\nvoid M();\n}")]
    [InlineData("{0}\npublic delegate void D();")]
    [InlineData("{0}\npublic record R(int Value);")]
    [InlineData("{0}\npublic struct S { }")]
    [InlineData("public partial class P { }\n{0}\npartial class P { }")]
    [InlineData("{0}\n[System.Obsolete]\npublic class C { }")]
    [InlineData("{0}\n\npublic class C { }")]
    [InlineData("namespace N;\n{0}\npublic class C { }")]
    public async Task A_doc_comment_on_the_published_surface_passes(string template)
    {
        await Analysis.AssertPasses(template.Replace("{0}", Doc, StringComparison.Ordinal));
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DR 074 §6 - a doc comment off an externally visible member fails")]
    [Trait("Job", "contract: DR 074 §6 - a doc comment off an externally visible member fails")]
    [InlineData("{0}\nclass C { }", 1)]
    [InlineData("{0}\ninternal class C { }", 1)]
    [InlineData("public class C {\n{0}\nvoid M() { }\n}", 2)]
    [InlineData("public class C {\n{0}\nprivate void M() { }\n}", 2)]
    [InlineData("public class C {\n{0}\ninternal void M() { }\n}", 2)]
    [InlineData("public class C {\n{0}\nprivate protected void M() { }\n}", 2)]
    [InlineData("internal class C {\n{0}\npublic void M() { }\n}", 2)]
    [InlineData("public class C {\nprivate class Hidden {\n{0}\npublic void M() { }\n}\n}", 3)]
    [InlineData("public class C : System.IDisposable {\n{0}\nvoid System.IDisposable.Dispose() { }\n}", 2)]
    [InlineData("public class C { void M() {\n{0}\nvoid Local() { }\n} }", 2)]
    [InlineData("public class C { void M() {\n{0}\nreturn;\n} }", 2)]
    [InlineData("{0}\nnamespace N { }", 1)]
    [InlineData("public class C {\n{0}\n}", 2)]
    [InlineData("[System.Obsolete]\n{0}\npublic class C { }", 2)]
    [InlineData("public class C { public int X; {0}\n}", 1)]
    [InlineData("{0}\n// prose between\npublic class C { }", 1)]
    public async Task A_doc_comment_off_the_published_surface_fails(string template, int line)
    {
        foreach (var mode in new[] { DocumentationMode.None, DocumentationMode.Parse })
        {
            var diagnostics = await Analysis.Diagnostics(
                [(template.Replace("{0}", Doc, StringComparison.Ordinal), "Example.cs")], BuildProperties.Packable, mode);

            Assert.Contains(diagnostics, diagnostic => Analysis.Reason(diagnostic) == "surface" && Analysis.Line(diagnostic) == line);
        }
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("a project is packable through IsPackable=true or a non-empty PackageId alone")]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - a project is packable through IsPackable=true or a non-empty PackageId alone")]
    [InlineData("true", null)]
    [InlineData("True", null)]
    [InlineData(null, "Acme.Widgets")]
    [InlineData("false", "Acme.Widgets")]
    [InlineData("", "Acme.Widgets")]
    public async Task A_packable_project_publishes_its_public_members(string? isPackable, string? packageId)
    {
        await Analysis.AssertPasses($"{Doc}\npublic class C {{ }}", BuildProperties.With(isPackable, packageId));
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("a project neither IsPackable nor with a PackageId publishes nothing")]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - a project neither IsPackable nor with a PackageId publishes nothing")]
    [InlineData(null, null)]
    [InlineData("false", null)]
    [InlineData("false", "")]
    [InlineData("", " ")]
    [InlineData("yes", null)]
    public async Task A_project_that_is_not_packable_publishes_nothing(string? isPackable, string? packageId)
    {
        await Analysis.AssertFails($"{Doc}\npublic class C {{ }}", "surface", properties: BuildProperties.With(isPackable, packageId));
    }
}
