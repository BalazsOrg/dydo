namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Xunit.Abstractions;

[Collection("Integration")]
[Trait("Job", "trap: DYD-1817 round 2 rendered labels, YAML fences and alternate spellings changed document identity")]
public sealed class DocumentBoundaryTests(ITestOutputHelper output) : IDisposable
{
    private const string Guide = "---\narea: guides\ntype: guide\n---\n\n# Guide\n\n";
    private const string Metadata = "---\narea: guides\ntype: guide\nsummary: |\n  ~~~\n  [metadata](./hidden.md)\n---\n\n# Guide\n\n";
    private readonly DocsCase _project = new();

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    [InlineData(@"C:\", "")]
    [InlineData(@"C:\", "#details")]
    [InlineData(@"C:\\", "#details")]
    [InlineData(@"a\-b", "")]
    [InlineData("open [bracket", "")]
    [InlineData("[part]", "")]
    [InlineData("part [one] & *two*", "#details")]
    [InlineData("Read me!", "")]
    public void Fix_PreservesTheVisibleLabelAndClickableDestination(string label, string anchor)
    {
        var source = _project.Write("guides/source.md", Guide + $"[[target{anchor}|{label}]]\n");
        _project.Write("guides/target.md", Guide + "## Details\n");

        var fix = DydoCli.RunCombined("fix", source);
        Assert.True(fix.Code == 0, fix.Output);
        var body = File.ReadAllText(source)[Guide.Length..].TrimEnd();
        output.WriteLine("Rewritten Markdown: " + body);
        var link = Assert.Single(Markdown.Parse(body).Descendants<LinkInline>());
        Assert.False(link.IsImage);
        Assert.Equal("./target.md" + anchor, link.Url);
        Assert.Equal($"<p><a href=\"./target.md{anchor}\">{System.Net.WebUtility.HtmlEncode(label)}</a></p>",
            Markdown.ToHtml(body).Trim());
        if (label == "Read me!") Assert.Equal("[Read me!](./target.md)", body);
        var check = DydoCli.RunCombined("check", source);
        Assert.True(check.Code == 0, check.Output);
        var graph = DydoCli.RunCombined("graph", "guides/target.md", "--incoming");
        Assert.True(graph.Code == 0, graph.Output);
        Assert.Contains("guides/source.md:8", graph.Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    [InlineData("\n", "~~~")]
    [InlineData("\r\n", "~~~")]
    [InlineData("\n", "```")]
    public void CheckAndGraph_SeeBodyLinksAfterYamlAndIgnoreRealCode(string newline, string fence)
    {
        var body = "[missing](./absent.md)\n[read](./target.md#guide)\n\n" +
            fence + "\n[example](./example.md) [[code]]\n" + fence + "\n\n[again](./target.md)\n";
        var source = _project.Write("guides/source.md", (Metadata + body).Replace("\n", newline));
        _project.Write("guides/target.md", Guide);
        var check = DydoCli.RunCombined("check", source);
        var graph = DydoCli.RunCombined("graph", "guides/target.md", "--incoming");
        output.WriteLine(check.Output + graph.Output);
        Assert.True(check.Code == 1, check.Output);
        Assert.Contains("Line 11: Broken link: ./absent.md", check.Output);
        Assert.DoesNotContain("hidden.md", check.Output);
        Assert.DoesNotContain("example.md", check.Output);
        Assert.DoesNotContain("Wikilink found", check.Output);
        Assert.True(graph.Code == 0, graph.Output);
        Assert.Contains("guides/source.md:12", graph.Output);
        Assert.Contains("guides/source.md:18", graph.Output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    public void Fix_LeavesTheSameWikilinkInsideMetadataAndCodeUntouched()
    {
        var header = Metadata.Replace("[metadata](./hidden.md)", "[[target]]");
        const string example = "~~~\n[[target]]\n~~~\n";
        var source = _project.Write("guides/source.md", header + example + "[[target]]\n");
        _project.Write("guides/target.md", Guide);
        var fix = DydoCli.RunCombined("fix", source);
        Assert.True(fix.Code == 0, fix.Output);
        Assert.Equal(header + example + "[target](./target.md)\n", File.ReadAllText(source));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    public void Check_AnchorsAndRelatedSectionsStartAfterYaml()
    {
        _project.Write("guides/target.md", Metadata + "## Details\n");
        var idea = _project.Write("project/future-features/idea.md",
            Metadata.Replace("area: guides\ntype: guide", "area: project\ntype: concept\nstatus: idea") +
            "## Rationale\n\nUseful.\n\n## Related\n\n[read](../../guides/target.md#details)\n");
        var check = DydoCli.RunCombined("check", idea);
        Assert.True(check.Code == 0, check.Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    [InlineData("dydo/../other/start.md")]
    [InlineData("x/../dydo/../other/start.md")]
    [InlineData("./x/y/../../dydo/guides/../../other/start.md")]
    public void Graph_LeavingTheProjectDocsRootDoesNotRestartInsideIt(string input)
    {
        _project.Write("other/start.md", Guide);
        var graph = DydoCli.RunCombined("graph", input);
        Assert.True(graph.Code == 2, graph.Output);
        Assert.Contains(input, graph.Output);
        var local = DydoCli.RunCombined("graph", "x/../other/start.md");
        Assert.True(local.Code == 0, local.Output);
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    public void Graph_DistinctProjectFolderCannotClaimTheDocsRelativeName()
    {
        var other = Path.Combine(_project.Root, "Dydo");
        Skip.If(Directory.Exists(other), "Needs two distinct root names.");
        Directory.CreateDirectory(other);
        _project.Write("guides/setup.md", Guide);
        _project.Write("Dydo/guides/setup.md", Guide + "[nested](./nested.md)\n");
        _project.Write("Dydo/guides/nested.md", Guide);
        var graph = DydoCli.RunCombined("graph", "Dydo/guides/setup.md");
        Assert.True(graph.Code == 0, graph.Output);
        Assert.Contains("Dydo/guides/nested.md", graph.Output);
    }

    [SkippableFact]
    [Feature("dydo.casefold"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    public void Graph_ConfiguredRootIsAnAliasForTheStoredProjectFolder()
    {
        var stored = Path.Combine(_project.Root, "Dydo");
        Skip.IfNot(Directory.Exists(stored), "Needs a case-folding volume.");
        Directory.Move(_project.Docs, Path.Combine(_project.Root, "temporary-docs"));
        Directory.Move(Path.Combine(_project.Root, "temporary-docs"), stored);
        _project.Write("guides/setup.md", Guide + "[right](./right.md)\n");
        _project.Write("guides/right.md", Guide);
        _project.Write("Dydo/guides/setup.md", Guide + "[wrong](./wrong.md)\n");
        _project.Write("Dydo/guides/wrong.md", Guide);
        var graph = DydoCli.RunCombined("graph", "Dydo/guides/setup.md");
        Assert.True(graph.Code == 0, graph.Output);
        Assert.Contains("guides/right.md", graph.Output);
        Assert.DoesNotContain("wrong.md", graph.Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    [InlineData("Project/future-features/idea.md", "project/future-features/idea.md", "FutureFeatures require")]
    [InlineData("understand/About.md", "understand/about.md", "About.md is not customized")]
    [InlineData("nested/Understand/architecture.md", "nested/understand/architecture.md", "Architecture.md is not customized")]
    public void Check_OnlyTheActualRuleDocumentInheritsItsRule(string stored, string canonical, string warning)
    {
        var path = _project.Write(stored, Guide + "[Describe the project in 2-3 sentences]\n**Fill this in.**\n");
        var opens = File.Exists(_project.Doc(canonical));
        output.WriteLine("Canonical spelling opens stored file: " + opens);
        var check = DydoCli.RunCombined("check", path);
        Assert.True(check.Code is 0 or 1, check.Output);
        Assert.True(check.Output.Contains(warning) == opens, check.Output);
        if (opens) return;

        _project.Write(canonical, Guide);
        var twins = DydoCli.RunCombined("check", path);
        Assert.True(twins.Code is 0 or 1, twins.Output);
        Assert.DoesNotContain(warning, twins.Output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    public void Graph_ExcludesTheRealAgentWorkspace()
    {
        _project.Write("agents/workspace/topic.md", Guide);
        var graph = DydoCli.RunCombined("graph", "agents/workspace/topic.md");
        Assert.True(graph.Code == 2, graph.Output);
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered labels, YAML fences and alternate spellings changed document identity")]
    public void Graph_RetainsALiteralBackslashWorkspaceOnceSelected()
    {
        Skip.If(OperatingSystem.IsWindows(), "Backslash is a separator here.");
        const string literal = @"agents\workspace/topic.md";
        _project.Write(literal, Guide);
        _project.Write("agents/workspace/topic.md", Guide);
        var graph = DydoCli.RunCombined("graph", literal);
        output.WriteLine(graph.Output);
        Assert.True(graph.Code == 0, graph.Output);
    }

    public void Dispose() => _project.Dispose();
}
