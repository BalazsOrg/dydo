namespace DynaDocs.Tests.Integration;

using System.Text;
using System.Text.Json;
using Markdig;
using Xunit.Abstractions;

[Collection("Integration")]
public sealed class WikilinkBoundaryTests(ITestOutputHelper output) : IDisposable
{
    private const string Header = "---\r\narea: guides\r\ntype: guide\r\n---\r\n\r\n# Guide\r\n\r\n";
    private readonly DocsProject _project = new();

    [Theory]
    [Trait("Job", "trap: DYD-2675 an unfinished alias absorbed an existing inline HTML link")]
    [InlineData("<a href=\"https://example.com\">read</a>")]
    [InlineData("<A title='[[one]]' HREF='https://example.com'>read</A>")]
    [InlineData("<a href=\"https://example.com/[[one]]\">read</a>")]
    [InlineData("<a href=\"https://example.com\">[[one]]</a>")]
    [InlineData("<a href='https://example.com'><span>[[one]]</span></a>")]
    [InlineData("<a href='https://example.com'>read\r\n[[one]]</a>")]
    [InlineData("<a href='https://example.com'>read</a> and <a href='/other'>[[one]]</a>")]
    public void Fix_PreservesInlineAnchorBesideALiveLink(string anchor)
    {
        var prefix = $"[[one|unfinished {anchor} then ]]";
        var renderedAnchor = anchor.Replace("\r\n", "\n");
        Assert.Contains(renderedAnchor, Markdown.ToHtml(prefix + "[[two]]"));
        var html = VerifyRewrite(prefix + "[[two]]", prefix + "[two](./two.md)");
        Assert.Contains(renderedAnchor + " then ]]<a href=\"./two.md\">two</a>", html);
    }

    [Theory]
    [Trait("Job", "trap: DYD-2675 literal anchor text and other tag names must not hide a live wikilink")]
    [InlineData("[[two|`<a href='uri'>`]]", @"[\`\<a href='uri'>\`](./two.md)")]
    [InlineData(@"[[two|\<a href='uri'>]]", @"[\\\<a href='uri'>](./two.md)")]
    [InlineData("Text <abbr>[[two]]</abbr>", "Text <abbr>[two](./two.md)</abbr>")]
    [InlineData("Text <a href='uri'>read</a>[[two]]<a href='other'>more</a>",
        "Text <a href='uri'>read</a>[two](./two.md)<a href='other'>more</a>")]
    public void Fix_OnlyProtectsTheActualAnchor(string before, string expected)
    {
        VerifyRewrite(before, expected);
    }

    private string VerifyRewrite(string before, string expected)
    {
        foreach (var name in new[] { "one", "two" })
            _project.Write($"guides/{name}.md", Header + "## Details\r\n");
        var source = _project.Write("guides/source.md", Header + before + "\r\n");
        var originalHtml = Markdown.ToHtml(before);
        output.WriteLine("Original HTML: " + originalHtml);
        var initial = DydoCli.RunCombined("check", source);
        var fix = DydoCli.RunCombined("fix", source);
        var firstBytes = File.ReadAllBytes(source);
        var after = File.ReadAllText(source)[Header.Length..];
        var html = Markdown.ToHtml(after);
        var check = DydoCli.RunCombined("check", source);
        var stats = DydoCli.RunCombined("graph", "stats");
        var incoming = DydoCli.RunCombined("graph", "guides/two.md", "--incoming");
        var again = DydoCli.RunCombined("fix", source);
        var second = File.ReadAllText(source)[Header.Length..];
        var finalStats = DydoCli.RunCombined("graph", "stats");
        output.WriteLine(initial.Output + fix.Output + check.Output + stats.Output + incoming.Output + again.Output + finalStats.Output);
        output.WriteLine("Rewritten HTML: " + html);
        output.WriteLine("Bodies: " + JsonSerializer.Serialize(new { before, after, second }));
        Assert.True(fix.Code == 0, fix.Output);
        Assert.Equal(Encoding.UTF8.GetBytes(Header + expected + "\r\n"), firstBytes);
        Assert.Equal(1, initial.Code);
        Assert.Single(initial.Output.Split('\n'), line => line.Contains("Wikilink found:"));
        Assert.Contains("Converted 1 wikilinks to relative paths", fix.Output);
        Assert.Contains("Fixed 1 issues automatically.", fix.Output);
        Assert.True(check.Code == 0, check.Output);
        Assert.True(stats.Code == 0, stats.Output);
        Assert.Contains(", 1 internal links", stats.Output);
        Assert.True(incoming.Code == 0, incoming.Output);
        Assert.Contains("guides/source.md:", incoming.Output);
        Assert.True(again.Code == 0, again.Output);
        Assert.Contains("Fixed 0 issues automatically.", again.Output);
        Assert.Equal(firstBytes, File.ReadAllBytes(source));
        Assert.Equal(stats, finalStats);
        Assert.Contains("<a href=\"./two.md\">", html);
        return html;
    }

    public void Dispose() => _project.Dispose();
}
