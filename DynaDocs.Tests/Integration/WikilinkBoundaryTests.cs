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

    [Theory]
    [Trait("Job", "trap: DYD-2693 raw HTML anchors must keep their destination and label")]
    [InlineData("<a href=\"/original/[[one]]\">\r\nread\r\n</a>")]
    [InlineData("<A href='/original'>\r\n[[one]]\r\n</A>")]
    [InlineData("<div>\r\n<a href='/original/[[one]]'>read</a>\r\n</div>")]
    public void Fix_PreservesRawHtmlBeforeALiveParagraph(string block)
    {
        var prefix = block + "\r\n\r\n";
        var rendered = block.Replace("\r\n", "\n");
        Assert.Contains(rendered, Markdown.ToHtml(prefix + "[[two]]"));
        var html = VerifyRewrite(prefix + "[[two]]", prefix + "[two](./two.md)");
        Assert.Contains(rendered, html);
        Assert.Contains("<p><a href=\"./two.md\">two</a></p>", html);
    }

    [Theory]
    [Trait("Job", "trap: DYD-2693 escaping a reference collision erased the preceding unresolved wikilink")]
    [InlineData("[[missing]]", "name", "<!-- -->")]
    [InlineData("[[missing|pending]]", "name", "<!-- -->")]
    [InlineData("[[missing]]", "plain", "")]
    public void Fix_LeavesTheUnresolvedNeighborDetectable(string unresolved, string label, string separator)
    {
        const string definition = "\r\n\r\n[name]: https://example.com/other";
        var before = $"{unresolved}[[two|{label}]]{definition}";
        Assert.Equal($"<p>{unresolved}[[two|{label}]]</p>", Markdown.ToHtml(before).TrimEnd());
        var html = VerifyRewrite(before, $"{unresolved}{separator}[{label}](./two.md){definition}",
            unresolved: unresolved);
        Assert.Equal($"<p>{unresolved}{separator}<a href=\"./two.md\">{label}</a></p>", html.TrimEnd());

        _project.Write("guides/missing.md", Header + "## Details\r\n");
        var source = _project.DocPath("guides/source.md");
        var later = DydoCli.RunCombined("fix", source);
        var repaired = File.ReadAllText(source)[Header.Length..];
        output.WriteLine(later.Output + "Later: " + JsonSerializer.Serialize(repaired));
        Assert.True(later.Code == 0, later.Output);
        Assert.Contains("Converted 1 wikilinks to relative paths", later.Output);
        Assert.DoesNotContain("Ambiguous wikilink", later.Output);
        var display = unresolved == "[[missing]]" ? "missing" : "pending";
        Assert.Equal($"[{display}](./missing.md){separator}[{label}](./two.md){definition}\r\n", repaired);
        Assert.Equal($"<p><a href=\"./missing.md\">{display}</a>{separator}<a href=\"./two.md\">{label}</a></p>",
            Markdown.ToHtml(repaired).TrimEnd());
        Assert.Equal(0, DydoCli.RunCombined("check", source).Code);
        Assert.Contains(", 2 internal links", DydoCli.RunCombined("graph", "stats").Output);
    }

    private const string Anchor = "<a href=\"/original/[[one]]\">\r\nread";
    private const string Open = "<div>\r\n" + Anchor;
    private const string Note = "<hr><!-- note\r\n\r\n";
    private const string Close = " --></a>\r\n</div>";

    [Theory]
    [Trait("Job", "trap: DYD-2704 a raw HTML block ended before its clickable anchor label")]
    [InlineData(Anchor, "</a>")]
    [InlineData("Start <a href=\"/original/[[one]]\">read", "</a>")]
    [InlineData(Anchor, "more</a>")]
    [InlineData(Open, "</a>\r\n</div>")]
    [InlineData(Open, Note + "<pre>example</pre>" + Close)]
    [InlineData(Open, Note + "<?x?>" + Close)]
    [InlineData(Open, Note + "<![CDATA[</a>]]>" + Close)]
    [InlineData(Open, Note + "<script></a></script>" + Close)]
    [InlineData(Open, Note + "<!DOCTYPE html>" + Close)]
    public void Fix_PreservesAnAnchorAcrossParagraphs(string open, string close)
    {
        var prefix = $"{open}\r\n\r\n[[one]]\r\n\r\n{close}\r\n\r\n";
        var before = prefix + "[[two]]";
        var original = Markdown.ToHtml(before).TrimEnd();
        Assert.Contains("<a href=\"/original/[[one]]\">", original);
        Assert.Contains("<p>[[one]]</p>", original);
        Assert.EndsWith("<p>[[two]]</p>", original);
        var html = VerifyRewrite(before, prefix + "[two](./two.md)");
        Assert.Equal(original.Replace("[[two]]", "<a href=\"./two.md\">two</a>"), html.TrimEnd());
    }

    [Theory]
    [Trait("Job", "trap: DYD-2704 HTML attributes and comments cannot close the label or hide adjacent links")]
    [InlineData("<hr title='</a>'>")]
    [InlineData("<!-- </a> -->")]
    [InlineData("<script></a></script>")]
    [InlineData(Note + "<?x?>--><script></a></script>")]
    [InlineData(Note + "<pre></a></pre> -->")]
    public void Fix_ProtectsOnlyTheLabelBetweenRealTags(string literal)
    {
        var anchor = $"<a href='/original'>\r\n\r\n{literal}\r\n\r\n[[one]]\r\n\r\nend</a>";
        var before = "[[two]]\r\n\r\n" + anchor + "[[two]]";
        var original = Markdown.ToHtml(before).TrimEnd();
        Assert.Contains("<p>[[one]]</p>", original);
        var html = VerifyRewrite(before, "[two](./two.md)\r\n\r\n" + anchor + "[two](./two.md)", 2);
        Assert.Equal(original.Replace("[[two]]", "<a href=\"./two.md\">two</a>"), html.TrimEnd());
    }

    [Theory]
    [Trait("Job", "trap: DYD-2717 an HTML comment hid a live anchor tag on its closing line")]
    [InlineData("", "<!-- note -->")]
    [InlineData("", "<!-- note\r\ncontinued --> ")]
    [InlineData("<!-- note -->", "")]
    [InlineData("<!-- first --><!-- second -->", "<!-- third -->")]
    [InlineData("<!-- <a href='/fake'>\r\n</a> -->", "<!-- </a> --><!-- end -->")]
    public void Fix_PreservesLiveAnchorTagsFollowingComments(string beforeOpen, string beforeClose)
    {
        var prefix = beforeOpen + "<a href=\"/original/[[one]]\">\r\nread\r\n\r\n[[one]]\r\n\r\n"
            + beforeClose + "</a>\r\n\r\n";
        var before = prefix + "[[two]]";
        var original = Markdown.ToHtml(before).TrimEnd();
        Assert.Contains("<a href=\"/original/[[one]]\">", original);
        Assert.Contains("<p>[[one]]</p>", original);
        Assert.EndsWith("</a>\n<p>[[two]]</p>", original.Replace("\r\n", "\n"));
        var html = VerifyRewrite(before, prefix + "[two](./two.md)");
        Assert.Equal(original.Replace("[[two]]", "<a href=\"./two.md\">two</a>"), html.TrimEnd());
    }

    [Theory]
    [Trait("Job", "trap: DYD-2717 apparent opening and closing tags in comments must leave the middle link live")]
    [InlineData("<!-- <a href='/fake'> -->", "<!-- </a> -->")]
    [InlineData("<!-- first\r\n<a href='/fake'>\r\n-->", "<!-- last\r\n</a> -->")]
    [InlineData("<!-- first --><!-- <a href='/fake'> -->", "<!-- </a> --><!-- last -->")]
    [InlineData("Text <!-- <a href='/fake/[[one]]'> -->", "More <!-- </a> -->")]
    [InlineData("Text <!-- <a href='/fake'>\r\n[[one]] -->", "More <!-- </a> -->")]
    public void Fix_IgnoresAnchorTagsInsideComments(string first, string last)
    {
        var before = $"{first}\r\n\r\n[[two]]\r\n\r\n{last}";
        var original = Markdown.ToHtml(before).TrimEnd();
        Assert.Contains("<p>[[two]]</p>", original);
        var html = VerifyRewrite(before, $"{first}\r\n\r\n[two](./two.md)\r\n\r\n{last}");
        Assert.Equal(original.Replace("[[two]]", "<a href=\"./two.md\">two</a>"), html.TrimEnd());
    }

    [Theory]
    [Trait("Job", "trap: DYD-2717 only live tags in a mixed HTML block delimit the clickable label")]
    [InlineData("<div>\r\n<a href='/original'><!-- </a> -->", "<!-- <a href='/fake'> --></a></div>")]
    [InlineData("Text <a href='/original'><!-- </a> -->", "End <!-- <a href='/fake'> --></a>")]
    public void Fix_PairsRealAnchorsAroundCommentedTags(string open, string close)
    {
        var prefix = $"{open}\r\n\r\n[[one]]\r\n\r\n{close}\r\n\r\n";
        var before = prefix + "[[two]]";
        var original = Markdown.ToHtml(before).TrimEnd();
        Assert.Contains("<p>[[one]]</p>", original);
        var html = VerifyRewrite(before, prefix + "[two](./two.md)");
        Assert.Equal(original.Replace("[[two]]", "<a href=\"./two.md\">two</a>"), html.TrimEnd());
    }

    [Theory]
    [Trait("Job", "trap: DYD-2730 HTML comments can outlive a Markdown block boundary")]
    [InlineData(Anchor + "\r\n<!-- note\r\n\r\n<hr>\r\n</a>\r\n-->\r\n\r\n[[one]]\r\n\r\n</a>\r\n</div>")]
    [InlineData("<a href='/original'>\r\n\r\n[[one]]\r\n\r\n<div><!-- note\r\n\r\n<hr>\r\n--></a>\r\n</div>")]
    [InlineData("<!-- note\r\n\r\n[[one]]\r\n\r\n<hr>\r\n<a href='/fake'>\r\n-->", "\r\n\r\n</a>")]
    [InlineData("<!-- note\r\n\r\nText <a href='/fake' title='-->'>", "\r\n\r\n</a>")]
    [InlineData("<hr title='<!--'>\r\n<a href='/original'>\r\n\r\n[[one]]\r\n\r\n</a>\r\n</div>")]
    [InlineData("<!-- note\r\n\r\n<hr>\r\n--><a href='/original'>\r\n\r\n[[one]]\r\n\r\n</a>")]
    [InlineData(Note + "<pre></pre> --><a href='/original'>\r\n\r\n[[one]]\r\n\r\n</a>")]
    [InlineData("<a href='/original'><!-- note\r\n\r\n`-->`\r\n\r\n<hr>\r\n</a>\r\n-->\r\n\r\n[[one]]\r\n\r\n</a>")]
    public void Fix_TracksCommentsAcrossHtmlBlocks(string block, string suffix = "")
    {
        var prefix = $"<div>\r\n{block}\r\n\r\n";
        var before = prefix + "[[two]]" + suffix;
        var original = Markdown.ToHtml(before).TrimEnd();
        Assert.Contains("<p>[[two]]</p>", original);
        var html = VerifyRewrite(before, before.Replace("[[two]]", "[two](./two.md)"));
        Assert.Equal(original.Replace("[[two]]", "<a href=\"./two.md\">two</a>"), html.TrimEnd());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2704 a later resolution displayed an image instead of a link beside literal punctuation")]
    public void Fix_PreservesTheBangWhenTheMissingFileAppears()
    {
        const string definition = "\r\n\r\n[name]: https://example.com/other";
        const string before = "![[missing]][[two|name]]" + definition;
        const string tail = "<!-- -->[name](./two.md)" + definition;
        Assert.Equal("<p>![[missing]][[two|name]]</p>", Markdown.ToHtml(before).TrimEnd());
        var html = VerifyRewrite(before, "![[missing]]" + tail, unresolved: "[[missing]]");
        Assert.Equal($"<p>![[missing]]<!-- -->{NewLink}</p>", html.TrimEnd());

        _project.Write("guides/missing.md", Header + "## Details\r\n");
        var source = _project.DocPath("guides/source.md");
        var later = DydoCli.RunCombined("fix", source);
        var repaired = File.ReadAllText(source);
        var rendered = Markdown.ToHtml(repaired[Header.Length..]).TrimEnd();
        var check = DydoCli.RunCombined("check", source);
        var graph = DydoCli.RunCombined("graph", "stats");
        var again = DydoCli.RunCombined("fix", source);
        output.WriteLine(later.Output + rendered + "\n" + check.Output + graph.Output + again.Output);
        Assert.True(later.Code == 0, later.Output);
        Assert.Contains("Converted 1 wikilinks to relative paths", later.Output);
        Assert.DoesNotContain("Ambiguous wikilink", later.Output);
        Assert.True(check.Code == 0, check.Output);
        Assert.Contains(", 2 internal links", graph.Output);
        Assert.Equal($"<p>!<a href=\"./missing.md\">missing</a><!-- -->{NewLink}</p>", rendered);
        Assert.Equal(Header + @"\![missing](./missing.md)" + tail + "\r\n", repaired);
        Assert.Equal(0, again.Code);
        Assert.Contains("Fixed 0 issues automatically.", again.Output);
        Assert.Equal(Encoding.UTF8.GetBytes(repaired), File.ReadAllBytes(source));
        Assert.Equal(graph, DydoCli.RunCombined("graph", "stats"));
    }

    [Theory]
    [Trait("Job", "trap: DYD-2704 preserve literal punctuation without creating images or double escaping")]
    [InlineData("!", @"\!", "!")]
    [InlineData("!!", @"!\!", "!!")]
    [InlineData(@"\!", @"\!", "!")]
    [InlineData(@"\\!", @"\\\!", @"\!")]
    [InlineData("?", "?", "?")]
    [InlineData("", "", "")]
    public void Fix_KeepsPunctuationBesideAClickableLink(string prefix, string encoded, string visible)
    {
        var before = prefix + "[[two|name]]";
        Assert.Equal($"<p>{visible}[[two|name]]</p>", Markdown.ToHtml(before).TrimEnd());
        var html = VerifyRewrite(before, encoded + "[name](./two.md)");
        Assert.Equal($"<p>{visible}{NewLink}</p>", html.TrimEnd());
    }

    private string VerifyRewrite(string before, string expected, int count = 1, string? unresolved = null)
    {
        if (unresolved == null)
            _project.Write("guides/one.md", Header + "## Details\r\n");
        _project.Write("guides/two.md", Header + "## Details\r\n");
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
        Assert.Equal(count + (unresolved == null ? 0 : 1), initial.Output.Split("Wikilink found:").Length - 1);
        Assert.Contains($"Converted {count} wikilinks to relative paths", fix.Output);
        Assert.Contains($"Fixed {count} issues automatically.", fix.Output);
        if (unresolved == null)
            Assert.True(check.Code == 0, check.Output);
        else
        {
            Assert.Contains($"Line 8: Wikilink found: {unresolved}", initial.Output);
            Assert.Contains("Line 8: Wikilink found: [[two|", initial.Output);
            Assert.Contains($"Ambiguous wikilink: {unresolved}", fix.Output);
            Assert.Equal(1, check.Code);
            Assert.Single(check.Output.Split('\n'), line => line.Contains("Wikilink found:"));
            Assert.Contains($"Line 8: Wikilink found: {unresolved}", check.Output);
            Assert.Contains($"Ambiguous wikilink: {unresolved}", again.Output);
            Assert.Equal(check, DydoCli.RunCombined("check", source));
        }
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
