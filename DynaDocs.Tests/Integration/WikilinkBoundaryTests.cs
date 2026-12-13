namespace DynaDocs.Tests.Integration;

using System.Text;
using System.Text.Json;
using Markdig;
using Xunit.Abstractions;

[Collection("Integration")]
public sealed class WikilinkBoundaryTests(ITestOutputHelper output) : IDisposable
{
    private const string Header = "---\r\narea: guides\r\ntype: guide\r\n---\r\n\r\n# Guide\r\n\r\n";
    private const string Definitions = "\r\n\r\n[read]: https://example.com/original\r\n[name]: https://example.com/other";
    private const string OriginalLink = "<a href=\"https://example.com/original\">read</a>";
    private const string NewLink = "<a href=\"./two.md\">name</a>";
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

    [Theory]
    [Trait("Job", "trap: DYD-2675 a generated label turned literal text into a full reference")]
    [InlineData("[read]", @"[read\]", "[read]")]
    [InlineData("[plain]", @"[plain\]", "[plain]")]
    [InlineData("![read]", @"![read\]", "![read]")]
    [InlineData("[read][]", "[read][]", OriginalLink)]
    [InlineData("[read][read]", "[read][read]", OriginalLink)]
    [InlineData("[read] ", "[read] ", OriginalLink + " ")]
    [InlineData(@"\[read]", @"\[read]", "[read]")]
    [InlineData("text]", "text]", "text]")]
    public void Fix_PreservesTheRenderedNeighborWithBothDefinitions(string prefix, string encoded, string visible)
    {
        var before = prefix + "[[two|name]]" + Definitions;
        Assert.Equal($"<p>{visible}[[two|name]]</p>", Markdown.ToHtml(before).TrimEnd());
        var html = VerifyRewrite(before, encoded + "[name](./two.md)" + Definitions);
        Assert.Equal($"<p>{visible}{NewLink}</p>", html.TrimEnd());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2675 complete document definitions can capture multiple labels after earlier edits")]
    public void Fix_SeparatesOnlyTheCollidingReferencesAfterOffsetsChange()
    {
        const string before = "🌍 [read][[two|NAME]] [read][][[two|name]] [plain][[two|name]]" + Definitions;
        Assert.Equal($"<p>🌍 [read][[two|NAME]] {OriginalLink}[[two|name]] [plain][[two|name]]</p>",
            Markdown.ToHtml(before).TrimEnd());
        var html = VerifyRewrite(before,
            @"🌍 [read\][NAME](./two.md) [read][][name](./two.md) [plain\][name](./two.md)" + Definitions, 3);
        Assert.Equal($"<p>🌍 [read]<a href=\"./two.md\">NAME</a> {OriginalLink}{NewLink} [plain]{NewLink}</p>",
            html.TrimEnd());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2675 a label without a matching definition needs no extra escaping")]
    public void Fix_LeavesTheLiteralNeighborUnchangedWithoutACollision()
    {
        const string before = "[read][[two|plain]]" + Definitions;
        Assert.Equal("<p>[read][[two|plain]]</p>", Markdown.ToHtml(before).TrimEnd());
        var html = VerifyRewrite(before, "[read][plain](./two.md)" + Definitions);
        Assert.Equal("<p>[read]<a href=\"./two.md\">plain</a></p>", html.TrimEnd());
    }

    private string VerifyRewrite(string before, string expected, int count = 1)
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
        Assert.Equal(count, initial.Output.Split("Wikilink found:").Length - 1);
        Assert.Contains($"Converted {count} wikilinks to relative paths", fix.Output);
        Assert.Contains($"Fixed {count} issues automatically.", fix.Output);
        Assert.True(check.Code == 0, check.Output);
        Assert.True(stats.Code == 0, stats.Output);
        Assert.Contains($", {count} internal links", stats.Output);
        Assert.True(incoming.Code == 0, incoming.Output);
        Assert.Equal(count, incoming.Output.Split("guides/source.md:").Length - 1);
        Assert.True(again.Code == 0, again.Output);
        Assert.Contains("Fixed 0 issues automatically.", again.Output);
        Assert.Equal(firstBytes, File.ReadAllBytes(source));
        Assert.Equal(stats, finalStats);
        Assert.Contains("<a href=\"./two.md\">", html);
        return html;
    }

    public void Dispose() => _project.Dispose();
}
