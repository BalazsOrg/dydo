using Dytest.TestTags;
using Microsoft.CodeAnalysis;

namespace Dydo.Analyzers.Tests;

public sealed class PlacementTests
{
    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DR 074 §1 - every comment trivia in a syntax tree is claimed, wherever it sits")]
    [Trait("Job", "contract: DR 074 §1 - every comment trivia in a syntax tree is claimed, wherever it sits")]
    [InlineData("class C { void M() {\n// body\n} }", 2)]
    [InlineData("class C { int x = 1; // trailing\n}", 1)]
    [InlineData("class C { void M(/* parameter */ int a) { } }", 1)]
    [InlineData("class C { int x = 1/* abutting */; }", 1)]
    [InlineData("class C { System.Action a = () => { /* lambda */ }; }", 1)]
    [InlineData("class C { int P { get { /* accessor */ return 1; } } }", 1)]
    [InlineData("class C { }\n// end of file", 2)]
    [InlineData("#if DEBUG // directive\n#endif\nclass C { }", 1)]
    [InlineData("#region Section\n// inside a region\nclass C { }\n#endregion", 2)]
    [InlineData("// Vendor shim needs this.\n#pragma warning disable CS0618 // Vendor shim.\nclass C { }", 1)]
    public async Task A_comment_outside_the_forms_fails_wherever_it_sits(string source, int line)
    {
        await Analysis.AssertFails(source, "form", line);
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DR 074 §3 - an allowed form passes wherever it sits")]
    [Trait("Job", "contract: DR 074 §3 - an allowed form passes wherever it sits")]
    [InlineData("class C { int x = 1/* TODO(remove-when: Roslyn 5 ships) */; }")]
    [InlineData("class C { void M() {\n// QUIRK(Roslyn): Generator omits nullable annotations.\n} }")]
    [InlineData("class C { void M() {\n#pragma warning disable CS0168 // Fixture keeps the local.\nint unused;\n#pragma warning restore CS0168 // Fixture ends here.\n} }")]
    [InlineData("class C { string Value => \"// TODO and /* prose */\"; }")]
    public async Task An_allowed_form_passes_wherever_it_sits(string source)
    {
        await Analysis.AssertPasses(source);
    }

    [Fact]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DR 074 §5 - a form is one line, so prose on the next line fails on its own")]
    [Trait("Job", "contract: DR 074 §5 - a form is one line, so prose on the next line fails on its own")]
    public async Task Prose_after_a_quirk_line_fails_on_its_own_line()
    {
        await Analysis.AssertFails("// QUIRK(Roslyn): Generator omits\n// nullable annotations.\nclass C { }", "form", line: 2);
    }

    [Fact]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Edge("consecutive /// lines are one doc comment, reported once in either documentation mode")]
    [Trait("Job", "edge: consecutive /// lines are one doc comment, reported once in either documentation mode")]
    public async Task Consecutive_doc_lines_report_once()
    {
        await Analysis.AssertFails("class C { void M() {\n/// One.\n/// Two.\n/// Three.\nint x = 1;\n} }", "surface", line: 2);
    }

    [Fact]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Edge("two comments on one line are each a comment")]
    [Trait("Job", "edge: two comments on one line are each a comment")]
    public async Task Two_comments_on_one_line_report_twice()
    {
        foreach (var mode in new[] { DocumentationMode.None, DocumentationMode.Parse })
        {
            var diagnostics = await Analysis.Diagnostics([("/* First. */ /* Second. */\nclass C { }", "Example.cs")], BuildProperties.Packable, mode);
            Assert.Equal([0, 13], diagnostics.Select(diagnostic => diagnostic.Location.SourceSpan.Start));
        }
    }
}
