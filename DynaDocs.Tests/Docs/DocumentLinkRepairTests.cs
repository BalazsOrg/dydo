namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Xunit.Abstractions;

[Collection("Integration")]
[Trait("Job", "trap: DYD-1817 round 1 rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
public sealed class DocumentLinkRepairTests(ITestOutputHelper output) : IDisposable
{
    private const string Guide = "---\narea: guides\ntype: guide\n---\n\n# Guide\n\n";
    private readonly DocsCase _project = new();

    [SkippableTheory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
    [InlineData(@"a\-b", "[[target]]", "")]
    [InlineData(@"a\-b", "[[target#details|Read]]", "#details")]
    [InlineData(@"a\)", "[[target]]", "")]
    [InlineData("100%23 #1 (draft)", "[[target]]", "")]
    public void Fix_CommonMarkNavigatesToTheOriginalDocument(string folder, string wiki, string fragment)
    {
        Skip.If(OperatingSystem.IsWindows() && folder.Contains('\\'), "Backslash separates folders here.");
        var source = _project.Write("guides/from/source.md", Guide + wiki + "\n");
        var target = _project.Write($"guides/{folder}/target.md", Guide + "## Details\n");

        var fix = DydoCli.RunCombined("fix", source);
        Assert.True(fix.Code == 0, fix.Output);
        var content = File.ReadAllText(source);
        output.WriteLine("Rewritten Markdown: " + content[Guide.Length..].TrimEnd());
        var link = Assert.Single(Markdown.Parse(content).Descendants<LinkInline>());
        var url = Assert.IsType<string>(link.Url);
        var path = url.Split('#')[0];
        Assert.Equal(fragment, url[path.Length..]);
        var destination = Path.GetFullPath(Uri.UnescapeDataString(path), Path.GetDirectoryName(source)!);
        Assert.Equal(target, destination);
        Assert.Equal(Guide + "## Details\n", File.ReadAllText(destination));

        var check = DydoCli.RunCombined("check", source);
        Assert.True(check.Code == 0, check.Output);
        var graph = DydoCli.RunCombined("graph", target, "--incoming");
        Assert.True(graph.Code == 0, graph.Output);
        Assert.Contains("guides/from/source.md:", graph.Output);
    }

    [SkippableTheory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
    [InlineData(@"a\-b", "a-b")]
    [InlineData(@"a\\-b", @"a\-b")]
    [InlineData(@"a\b", @"a\b")]
    [InlineData("a%5C-b", @"a\-b")]
    [InlineData("a%255C-b", "a%5C-b")]
    [InlineData(@"a\(b\)", "a(b)")]
    public void CheckAndGraph_FollowTheRenderedDestinationOnce(string spelling, string folder)
    {
        Skip.If(OperatingSystem.IsWindows(), "Fixture includes literal backslashes.");
        var source = _project.Write("guides/start.md", Guide + $"[read](./{spelling}/page.md#right)\n");
        _project.Write("guides/a-b/page.md", Guide + "## Wrong\n");
        _project.Write(@"guides/a\-b/page.md", Guide + "## Wrong\n");
        _project.Write("guides/a%5C-b/page.md", Guide + "## Wrong\n");
        _project.Write($"guides/{folder}/page.md", Guide + "## Right\n");

        var check = DydoCli.RunCombined("check", source);
        Assert.True(check.Code == 0, check.Output);
        var graph = DydoCli.RunCombined("graph", "guides/start.md");
        Assert.True(graph.Code == 0, graph.Output);
        Assert.Contains($"[degree 1] guides/{folder}/page.md", graph.Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
    [InlineData("dydo/guides/setup.md")]
    [InlineData("dydo/guides/../guides/setup.md")]
    [InlineData("./dydo/guides/setup.md")]
    [InlineData("other/../dydo/guides/setup.md")]
    [InlineData("guides/./setup")]
    [InlineData(null)]
    public void Graph_ResolvesQualifiedPathsBeforeLookingForShortNames(string? input)
    {
        var path = _project.Write("guides/setup.md", Guide + "[right](./right.md)\n");
        _project.Write("guides/right.md", Guide);
        _project.Write("dydo/guides/setup.md", Guide + "[wrong](./wrong.md)\n");
        _project.Write("dydo/guides/wrong.md", Guide);

        var graph = DydoCli.RunCombined("graph", input ?? path);
        Assert.True(graph.Code == 0, $"{input}\n{graph.Output}");
        Assert.Contains("guides/right.md", graph.Output);
        Assert.DoesNotContain("wrong.md", graph.Output);

        var nested = DydoCli.RunCombined("graph", "dydo/dydo/guides/setup.md");
        Assert.True(nested.Code == 0, nested.Output);
        Assert.Contains("dydo/guides/wrong.md", nested.Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
    [InlineData("start")]
    [InlineData("guides/start.md")]
    [InlineData("./start.md")]
    [InlineData("./dydo/../other/guides/start.md")]
    public void Graph_RejectsAmbiguousNamesAndUnrelatedSuffixes(string input)
    {
        _project.Write("other/guides/start.md", Guide);
        _project.Write("elsewhere/start.md", Guide);
        var graph = DydoCli.RunCombined("graph", input);
        Assert.True(graph.Code == 2, $"{input}\n{graph.Output}");
        Assert.Contains(input, graph.Output);

        _project.Write("guides/unique.md", Guide);
        var unique = DydoCli.RunCombined("graph", "unique");
        Assert.True(unique.Code == 0, unique.Output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
    public void CheckAndGraph_UseAlternateCaseOnlyWhenTheVolumeOpensIt()
    {
        var source = _project.Write("guides/start.md", Guide + "[open](./Setup.md#guide)\n");
        _project.Write("guides/setup.md", Guide);
        var opens = File.Exists(_project.Doc("guides/Setup.md"));

        var check = DydoCli.RunCombined("check", source);
        var incoming = DydoCli.RunCombined("graph", "guides/setup.md", "--incoming");
        var query = DydoCli.RunCombined("graph", "guides/Setup.md");
        var shortName = DydoCli.RunCombined("graph", "Setup");
        var stats = DydoCli.RunCombined("graph", "stats");

        Assert.True(check.Code == (opens ? 0 : 1), check.Output);
        Assert.True(incoming.Code == 0, incoming.Output);
        Assert.True(incoming.Output.Contains("guides/start.md:") == opens, incoming.Output);
        Assert.True(query.Code == (opens ? 0 : 2), query.Output);
        Assert.True(shortName.Code == (opens ? 0 : 2), shortName.Output);
        Assert.True(stats.Code == 0, stats.Output);
        Assert.Contains($"{(opens ? 1 : 0)}  guides/setup.md", stats.Output);
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
    public void CheckAndGraph_SeparateUnselectedSpellingCannotBorrowTheSelectedDocsEdge()
    {
        _project.Write("guides/setup.md", Guide);
        Skip.If(File.Exists(_project.Doc("guides/setup.MD")), "The volume folds case.");
        _project.Write("guides/setup.MD", Guide);
        Skip.If(Directory.GetFiles(_project.Docs, "*.md", SearchOption.AllDirectories)
            .Contains(_project.Doc("guides/setup.MD")), "Both spellings are scanned.");
        var source = _project.Write("guides/start.md", Guide + "[open](./setup.MD)\n");

        var check = DydoCli.RunCombined("check", source);
        var incoming = DydoCli.RunCombined("graph", "guides/setup.md", "--incoming");

        Assert.True(check.Code == 1, check.Output);
        Assert.Contains("Broken link: ./setup.MD", check.Output);
        Assert.True(incoming.Code == 0, incoming.Output);
        Assert.DoesNotContain("guides/start.md:", incoming.Output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("rendered destinations, volume aliases and qualified graph paths disagreed with the document on disk")]
    public void CheckAndGraph_ReadIndentedListLinksWithTitlesAndEscapes()
    {
        var source = _project.Write("guides/start.md", Guide +
            "- Outer\n    - [open](./a\\(b\\).md#guide \"title\")\n    - [missing](./absent.md)\n");
        _project.Write("guides/a(b).md", Guide);

        var check = DydoCli.RunCombined("check", source);
        var graph = DydoCli.RunCombined("graph", "guides/start.md");

        Assert.True(check.Code == 1, check.Output);
        Assert.Contains("Broken link: ./absent.md", check.Output);
        Assert.DoesNotContain("Broken link: ./a(", check.Output);
        Assert.True(graph.Code == 0, graph.Output);
        Assert.Contains("guides/a(b).md", graph.Output);
    }

    public void Dispose() => _project.Dispose();
}
