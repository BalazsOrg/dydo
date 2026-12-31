using Dytest.TestTags;
using Microsoft.CodeAnalysis;

namespace Dydo.Analyzers.Tests;

public sealed class RuleMessageTests
{
    [Fact]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("the rule is on at error by default")]
    [Trait("Job", "contract: DYD-1609 acceptance 6 - the rule is on at error by default")]
    public void The_rule_is_an_error_enabled_by_default()
    {
        var rule = Assert.Single(new CommentFormAnalyzer().SupportedDiagnostics);

        Assert.Equal(("DYDA001", DiagnosticSeverity.Error, true), (rule.Id, rule.DefaultSeverity, rule.IsEnabledByDefault));
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("the message says where the prose belongs, names what failed and cites dydo DR 074")]
    [Trait("Job", "contract: DYD-1609 acceptance 5 - the message says where the prose belongs, names what failed and cites dydo DR 074")]
    [InlineData("// Why.\nclass C { }", "This comment is not an allowed form.")]
    [InlineData("#pragma warning disable CS0618\nclass C { }", "This tool directive needs a one-line reason after its separator (' -- ', or '//' after a #pragma warning), with at least one word.")]
    [InlineData("/// <summary>Why.</summary>\nclass C { }", "This doc comment is off the published surface")]
    [InlineData("// QUIRK(Vendor): Lives in src/app/main beside it.\nclass C { }", "This comment holds a path ('src/app/main').")]
    [InlineData("// QUIRK(Vendor): Read at Name.cs:42 first.\nclass C { }", "This comment holds a file:line reference ('Name.cs:42').")]
    [InlineData("// QUIRK(Vendor): Since ab05c7f it drops.\nclass C { }", "This comment holds a commit hash ('ab05c7f').")]
    [InlineData("// QUIRK(Vendor): Drops it now.\nclass C { }", "This comment holds a time word ('now.').")]
    [InlineData("/// <summary>One.</summary>\n/// <remarks>Two.</remarks>\npublic class C { }", "This doc comment carries <remarks>")]
    [InlineData("/// <returns>One\n/// two.</returns>\npublic class C { }", "This doc comment's <returns> runs past one line.")]
    [InlineData("/// One.\n/// Two.\n/// Three.\npublic class C { }", "This doc comment's summary runs past 2 lines.")]
    public async Task The_message_names_the_failure_and_where_prose_belongs(string source, string failure)
    {
        var diagnostic = Assert.Single(await Analysis.Diagnostics([(source, "Example.cs")], BuildProperties.Packable, DocumentationMode.None));
        var message = Analysis.Message(diagnostic);

        Assert.StartsWith(failure, message, StringComparison.Ordinal);
        Assert.Contains("say it in a name, a type or a test, or record it in a DR or an issue", message, StringComparison.Ordinal);
        Assert.EndsWith("(dydo DR 074).", message, StringComparison.Ordinal);
    }
}
