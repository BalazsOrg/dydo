namespace DynaDocs.Tests.Integration;

using System.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Xunit.Abstractions;

[Collection("Integration")]
[Trait("Job", "trap: DYD-2634 fix rewrote identical inline code and let malformed aliases consume neighboring links")]
public sealed class WikilinkOccurrenceTests(ITestOutputHelper output) : IDisposable
{
    private const string Header = "---\r\narea: guides\r\ntype: guide\r\nsummary: |\r\n  [[target]]\r\n---\r\n\r\n# Guide\r\n\r\n";
    private readonly DocsProject _project = new();

    [Theory]
    [InlineData("`[[target]]` then [[target]]", "`[[target]]` then [target](./target.md)")]
    [InlineData("[[target]] then `[[target]]`", "[target](./target.md) then `[[target]]`")]
    [InlineData("``a ` [[target]] ` b`` then [[target]]", "``a ` [[target]] ` b`` then [target](./target.md)")]
    [InlineData("``[[target]]`` then [[target]]", "``[[target]]`` then [target](./target.md)")]
    [InlineData("Text ```a `` [[target]] `` b``` [[target]]", "Text ```a `` [[target]] `` b``` [target](./target.md)")]
    [InlineData("An unmatched ` then [[target]]", "An unmatched ` then [target](./target.md)")]
    [InlineData(@"An escaped \` then [[target]]", @"An escaped \` then [target](./target.md)")]
    [InlineData("🌍 ``code\r\n[[target]]\r\nmore`` then [[target]]", "🌍 ``code\r\n[[target]]\r\nmore`` then [target](./target.md)")]
    [InlineData("A `code\r\n[[target]]` then [[target]]", "A `code\r\n[[target]]` then [target](./target.md)")]
    [InlineData("> ``a\r\n> [[target]]`` then [[target]]", "> ``a\r\n> [[target]]`` then [target](./target.md)")]
    [InlineData("~~~ [[target]]\r\n[[target]]\r\n~~~\r\n[[target]]", "~~~ [[target]]\r\n[[target]]\r\n~~~\r\n[target](./target.md)")]
    [InlineData("`[[target]]`[[target]]``[[target]]``", "`[[target]]`[target](./target.md)``[[target]]``")]
    public void Fix_ConvertsOnlyTheLiveOccurrenceAroundCode(string before, string expected)
    {
        VerifyRewrite(before, expected, "./target.md");
    }

    [Theory]
    [InlineData("[[one|]] then [[two]]", "[[one|]] then [two](./two.md)")]
    [InlineData("[[one|]][[two]]", "[[one|]][two](./two.md)")]
    [InlineData("[[one|   ]] [[two]]", "[[one|   ]] [two](./two.md)")]
    [InlineData("[[one|unfinished [[two]]", "[[one|unfinished [two](./two.md)")]
    [InlineData("[[one unfinished [[two]]", "[[one unfinished [two](./two.md)")]
    [InlineData("[[two]] then [[one|]]", "[two](./two.md) then [[one|]]")]
    [InlineData("[[one|]] then [[two|part [2]]]", @"[[one|]] then [part \[2\]](./two.md)")]
    [InlineData("[[one|]] `[[two]]` [[two]]", "[[one|]] `[[two]]` [two](./two.md)")]
    public void Fix_MalformedNeighborsDoNotChangeTheLiveLink(string before, string expected)
    {
        VerifyRewrite(before, expected, "./two.md");
    }

    [Fact]
    public void Fix_RepeatedLinksKeepTheirOwnLabelsOffsetsAndAnchors()
    {
        VerifyRewrite(
            "☃ [[one|a]] [[target]] `[[target]]` [[one|]] [[two#details|[read]]] [[target]]\r\n[[one|a]]",
            @"☃ [a](./one.md) [target](./target.md) `[[target]]` [[one|]] [\[read\]](./two.md#details) [target](./target.md)" +
            "\r\n[a](./one.md)",
            "./one.md", "./target.md", "./two.md#details", "./target.md", "./one.md");
    }

    [Fact]
    public void Fix_CodeOnlyAndMalformedLinksNeedNoChanges()
    {
        const string text = "``[[target]]`` and [[one|]] and `[[two]]`";
        VerifyRewrite(text, text);
    }

    private void VerifyRewrite(string before, string expected, params string[] destinations)
    {
        foreach (var name in new[] { "one", "two", "target" })
            _project.Write($"guides/{name}.md", Header + "## Details\r\n");
        var source = _project.Write("guides/source.md", Header + before + "\r\n");
        var initial = DydoCli.RunCombined("check", source);
        var fix = DydoCli.RunCombined("fix", source);
        var actual = File.ReadAllText(source);
        output.WriteLine(initial.Output + fix.Output);
        output.WriteLine("Rewritten Markdown: " + actual[Header.Length..].TrimEnd().Replace("\r\n", "\\r\\n"));
        Assert.True(fix.Code == 0, fix.Output);
        Assert.Equal(Header + expected + "\r\n", actual);
        Assert.Equal(Encoding.UTF8.GetBytes(actual), File.ReadAllBytes(source));
        Assert.Equal(destinations.Length, initial.Output.Split("Wikilink found:").Length - 1);
        Assert.True(initial.Code == (destinations.Length == 0 ? 0 : 1), initial.Output);
        Assert.Contains($"Fixed {destinations.Length} issues automatically.", fix.Output);
        if (destinations.Length != 0)
            Assert.Contains($"Converted {destinations.Length} wikilinks to relative paths", fix.Output);
        Assert.DoesNotContain("Ambiguous wikilink", fix.Output);
        var rendered = Markdown.Parse(actual[Header.Length..]).Descendants<LinkInline>().Select(l => l.Url).ToArray();
        Assert.Equal(destinations, rendered);

        var check = DydoCli.RunCombined("check", source);
        Assert.True(check.Code == 0, check.Output);
        var stats = DydoCli.RunCombined("graph", "stats");
        Assert.True(stats.Code == 0, stats.Output);
        Assert.Contains($", {destinations.Length} internal links", stats.Output);
        foreach (var destination in destinations.GroupBy(url => url.Split('#')[0][2..]))
        {
            var graph = DydoCli.RunCombined("graph", $"guides/{destination.Key}", "--incoming");
            Assert.True(graph.Code == 0, graph.Output);
            Assert.Equal(destination.Count(), graph.Output.Split("guides/source.md:").Length - 1);
        }

        var again = DydoCli.RunCombined("fix", source);
        Assert.True(again.Code == 0, again.Output);
        Assert.Contains("Fixed 0 issues automatically.", again.Output);
        Assert.DoesNotContain("Converted", again.Output);
        Assert.DoesNotContain("Ambiguous wikilink", again.Output);
        Assert.Equal(Encoding.UTF8.GetBytes(actual), File.ReadAllBytes(source));
    }

    public void Dispose() => _project.Dispose();
}
