namespace DynaDocs.Tests.Docs;

using System.Text;
using Dytest.TestTags;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Xunit.Abstractions;

[Collection("Integration")]
[Trait("Job", "trap: DYD-2634 fix rewrote identical inline code and let malformed aliases consume neighboring links")]
public sealed class WikilinkOccurrenceTests(ITestOutputHelper output) : IDisposable
{
    private const string Header = "---\r\narea: guides\r\ntype: guide\r\nsummary: |\r\n  [[target]]\r\n---\r\n\r\n# Guide\r\n\r\n";
    private readonly DocsCase _project = new();

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("fix rewrote identical inline code and let malformed aliases consume neighboring links")]
    [InlineData("`[[target]]` then [[target]]", "`[[target]]` then [target](./target.md)")]
    [InlineData("[[target]] then `[[target]]`", "[target](./target.md) then `[[target]]`")]
    [InlineData("``a ` [[target]] ` b`` then [[target]]", "``a ` [[target]] ` b`` then [target](./target.md)")]
    [InlineData("``[[target]]`` then [[target]]", "``[[target]]`` then [target](./target.md)")]
    [InlineData("Text ```a `` [[target]] `` b``` [[target]]", "Text ```a `` [[target]] `` b``` [target](./target.md)")]
    [InlineData("An unmatched ` then [[target]]", "An unmatched ` then [target](./target.md)")]
    [InlineData(@"An escaped \` then [[target]]", @"An escaped \` then [target](./target.md)")]
    [InlineData("{U+1F30D} ``code\r\n[[target]]\r\nmore`` then [[target]]", "{U+1F30D} ``code\r\n[[target]]\r\nmore`` then [target](./target.md)")]
    [InlineData("A `code\r\n[[target]]` then [[target]]", "A `code\r\n[[target]]` then [target](./target.md)")]
    [InlineData("> ``a\r\n> [[target]]`` then [[target]]", "> ``a\r\n> [[target]]`` then [target](./target.md)")]
    [InlineData("~~~ [[target]]\r\n[[target]]\r\n~~~\r\n[[target]]", "~~~ [[target]]\r\n[[target]]\r\n~~~\r\n[target](./target.md)")]
    [InlineData("`[[target]]`[[target]]``[[target]]``", "`[[target]]`[target](./target.md)``[[target]]``")]
    public void Fix_ConvertsOnlyTheLiveOccurrenceAroundCode(string before, string expected)
    {
        VerifyRewrite(before.Replace("{U+1F30D}", "🌍"), expected.Replace("{U+1F30D}", "🌍"), "./target.md");
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("fix rewrote identical inline code and let malformed aliases consume neighboring links")]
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
    [Feature("dydo.docs"), EndToEndTest, Trap("fix rewrote identical inline code and let malformed aliases consume neighboring links")]
    public void Fix_RepeatedLinksKeepTheirOwnLabelsOffsetsAndAnchors()
    {
        VerifyRewrite(
            "☃ [[one|a]] [[target]] `[[target]]` [[one|]] [[two#details|[read]]] [[target]]\r\n[[one|a]]",
            @"☃ [a](./one.md) [target](./target.md) `[[target]]` [[one|]] [\[read\]](./two.md#details) [target](./target.md)" +
            "\r\n[a](./one.md)",
            "./one.md", "./target.md", "./two.md#details", "./target.md", "./one.md");
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("fix rewrote identical inline code and let malformed aliases consume neighboring links")]
    public void Fix_CodeOnlyAndMalformedLinksNeedNoChanges()
    {
        const string text = "``[[target]]`` and [[one|]] and `[[two]]`";
        VerifyRewrite(text, text);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("lost literal code or closing brackets from the clickable alias")]
    [Trait("Job", "trap: DYD-2646 lost literal code or closing brackets from the clickable alias")]
    [InlineData("Run `dydo check`", @"Run \`dydo check\`")]
    [InlineData("list[i[j]]", @"list\[i\[j\]\]")]
    [InlineData("list[i[j[k]]] and [more]", @"list\[i\[j\[k\]\]\] and \[more\]")]
    [InlineData("``a ` b`` [i[j]]", @"\`\`a \` b\`\` \[i\[j\]\]")]
    [InlineData("sample `[[two]]`", @"sample \`\[\[two\]\]\`")]
    [InlineData("close ]", @"close \]")]
    [InlineData("list[i[j]] after", @"list\[i\[j\]\] after")]
    [InlineData("left [ and left [", @"left \[ and left \[")]
    public void Fix_KeepsTheWholeAliasClickable(string alias, string escaped)
    {
        var html = VerifyRewrite($"[[target|{alias}]]", $"[{escaped}](./target.md)", "./target.md");
        Assert.Contains($"<a href=\"./target.md\">{alias}</a>", html);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("counted escaped examples as live occurrences")]
    [Trait("Job", "trap: DYD-2646 counted escaped examples as live occurrences")]
    [InlineData(@"\[[target]] then [[target]]", @"\[[target]] then [target](./target.md)")]
    [InlineData(@"\\[[target]] then \\\[[target]]", @"\\[target](./target.md) then \\\[[target]]")]
    [InlineData(@"\\\[[target]] then \\\\[[target]]", @"\\\[[target]] then \\\\[target](./target.md)")]
    [InlineData(@"[[one|]]\[[target]][[target]]", @"[[one|]]\[[target]][target](./target.md)")]
    public void Fix_OnlyOddBackslashRunsEscapeAnOpener(string before, string expected)
    {
        var html = VerifyRewrite(before, expected, "./target.md");
        Assert.Contains("<a href=\"./target.md\">target</a>", html);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("rewrote a literal example in an existing Markdown title")]
    [Trait("Job", "trap: DYD-2646 rewrote a literal example in an existing Markdown title")]
    [InlineData("[read](./one.md \"[[target]]\")")]
    [InlineData("[read](./one.md '[[target]]')")]
    [InlineData("[read](./one.md\r\n  \"[[target]]\")")]
    [InlineData("[read](./one.md ([[target]]))")]
    public void Fix_LeavesMarkdownTitlesIntact(string existing)
    {
        var html = VerifyRewrite(existing + " then [[target]]", existing + " then [target](./target.md)",
            1, "./one.md", "./target.md");
        Assert.Contains("<a href=\"./one.md\" title=\"[[target]]\">read</a>", html);
        Assert.Contains("<a href=\"./target.md\">target</a>", html);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("literal Markdown titles can also appear in reference definitions")]
    [Trait("Job", "trap: DYD-2646 literal Markdown titles can also appear in reference definitions")]
    public void Fix_LeavesReferenceTitlesIntact()
    {
        const string definition = "[read]: ./one.md \"[[target]]\"\r\n\r\n";
        VerifyRewrite(definition + "[[target]]", definition + "[target](./target.md)", "./target.md");
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("recovering from a malformed neighbor must retain alias boundaries")]
    [Trait("Job", "trap: DYD-2646 recovering from a malformed neighbor must retain alias boundaries")]
    public void Fix_MixedLiteralAndLiveAliasesStayIndependent()
    {
        const string prefix = @"[[one|unfinished \[[target]] `[[target]]` [[one|]]";
        var html = VerifyRewrite(prefix + "[[two#details|`run` [i[j]]]]" + @"\[[target]][[target]]",
            prefix + @"[\`run\` \[i\[j\]\]](./two.md#details)\[[target]][target](./target.md)",
            "./two.md#details", "./target.md");
        Assert.Contains("<a href=\"./two.md#details\">`run` [i[j]]</a>", html);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("unfinished aliases absorbed links created by the previous fix")]
    [Trait("Job", "trap: DYD-2656 unfinished aliases absorbed links created by the previous fix")]
    [InlineData("[[one|unfinished [[two]] then ]]", "[[one|unfinished [two](./two.md) then ]]")]
    [InlineData("[[one|`[[target]]`[[two]]]]", "[[one|`[[target]]`[two](./two.md)]]")]
    [InlineData(@"[[one|unfinished \\[[two]] then ]]", @"[[one|unfinished \\[two](./two.md) then ]]")]
    public void Fix_ConvertedNeighborStillEndsAnUnfinishedAlias(string before, string expected)
    {
        var html = VerifyRewrite(before, expected, "./two.md");
        Assert.Contains("<a href=\"./two.md\">two</a>", html);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("an existing Markdown link vanished into an unfinished wikilink")]
    [Trait("Job", "trap: DYD-2656 an existing Markdown link vanished into an unfinished wikilink")]
    [InlineData("[[one|unfinished [read](./two.md \"[[target]]\") then ]]")]
    [InlineData("[[one|unfinished [read](./two.md) then ]]")]
    [InlineData("[[one|`]]` [read](./two.md) then ]]")]
    [InlineData("[[one [read](./two.md) then ]]")]
    public void Fix_ExistingLinkCannotBecomePartOfAnUnfinishedToken(string text)
    {
        var html = VerifyRewrite(text, text, 0, "./two.md");
        Assert.Contains("<a href=\"./two.md\"", html);
        Assert.Contains(">read</a>", html);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a later bracket expression extended the clickable alias")]
    [Trait("Job", "trap: DYD-2656 a later bracket expression extended the clickable alias")]
    [InlineData(" and [array[i]] then ")]
    [InlineData("[array[i]]")]
    [InlineData(" `[[one]]` [array[i]] and [list[j]] ")]
    [InlineData(@" and [array[i]] \[[one]] ")]
    public void Fix_NeighboringBracketsStayOutsideTheLink(string between)
    {
        var html = VerifyRewrite("[[target|open []]" + between + "[[two]]",
            @"[open \[](./target.md)" + between + "[two](./two.md)", "./target.md", "./two.md");
        Assert.Contains("<a href=\"./target.md\">open [</a>", html);
        Assert.Contains("<a href=\"./two.md\">two</a>", html);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("multiple unmatched brackets must not claim a later expression")]
    [Trait("Job", "trap: DYD-2656 multiple unmatched brackets must not claim a later expression")]
    public void Fix_PreservesTheFirstClosingPairWhenNoLaterDelimiterExists()
    {
        var html = VerifyRewrite("[[target|left [ and left []] and [array[i]] then [[two]]",
            @"[left \[ and left \[](./target.md) and [array[i]] then [two](./two.md)",
            "./target.md", "./two.md");
        Assert.Contains("<a href=\"./target.md\">left [ and left [</a> and [array[i]]", html);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("Markdown links only separate the neighboring tokens, not the whole line")]
    [Trait("Job", "trap: DYD-2656 Markdown links only separate the neighboring tokens, not the whole line")]
    public void Fix_KeepsLiveLinksOnBothSidesOfAnExistingLink()
    {
        const string middle = "[[one|unfinished [read](./two.md \"[[target]]\") then ]]";
        var html = VerifyRewrite("[[target]]" + middle + "[[two#details|`run`]]",
            "[target](./target.md)" + middle + @"[\`run\`](./two.md#details)",
            2, "./target.md", "./two.md", "./two.md#details");
        Assert.Contains("<a href=\"./two.md\" title=\"[[target]]\">read</a>", html);
        Assert.Contains("<a href=\"./two.md#details\">`run`</a>", html);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("closing an alias too early cuts balanced groups and literal code short")]
    [Trait("Job", "trap: DYD-2656 closing an alias too early cuts balanced groups and literal code short")]
    public void Fix_BalancedGroupsCanContinuePastClosingPairs()
    {
        var html = VerifyRewrite("[[target|[array[i]] and `]]` [list[j]] after]][[two]]",
            @"[\[array\[i\]\] and \`\]\]\` \[list\[j\]\] after](./target.md)[two](./two.md)",
            "./target.md", "./two.md");
        Assert.Contains("<a href=\"./target.md\">[array[i]] and `]]` [list[j]] after</a>", html);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("an unfinished alias redirected a CommonMark autolink to a local document")]
    [Trait("Job", "trap: DYD-2665 an unfinished alias redirected a CommonMark autolink to a local document")]
    [InlineData("https://example.com", "https://example.com")]
    [InlineData("https://example.com/read?q=1#part", "https://example.com/read?q=1#part")]
    [InlineData("urn:isbn:1234", "urn:isbn:1234")]
    [InlineData("mailto:reader@example.com", "mailto:reader@example.com")]
    [InlineData("reader+guide@example.com", "mailto:reader+guide@example.com")]
    public void Fix_PreservesAutolinksInsideUnfinishedAliases(string label, string href)
    {
        var prefix = $"[[one|unfinished <{label}> then ]]";
        var html = VerifyRewrite(prefix + "[[two]]", prefix + "[two](./two.md)", "./two.md");
        Assert.Contains($"<a href=\"{href}\">{label}</a>", html);
        Assert.Contains("<a href=\"./two.md\">two</a>", html);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("wikilink syntax inside an autolink belongs to its URI")]
    [Trait("Job", "trap: DYD-2665 wikilink syntax inside an autolink belongs to its URI")]
    public void Fix_LeavesTheAutolinkItselfIntactBetweenLiveNeighbors()
    {
        const string uri = "<https://example.com/[[one]]>";
        var html = VerifyRewrite("[[target]]" + uri + "[[two#details|read]]",
            "[target](./target.md)" + uri + "[read](./two.md#details)", "./target.md", "./two.md#details");
        Assert.Contains(">https://example.com/[[one]]</a>", html);
        Assert.Contains("<a href=\"./two.md#details\">read</a>", html);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("an unfinished target must also stop at an autolink")]
    [Trait("Job", "trap: DYD-2665 an unfinished target must also stop at an autolink")]
    public void Fix_AnAutolinkCannotBecomePartOfTheWikilinkTarget()
    {
        const string text = "[[one <reader@example.com> then ]]";
        var html = VerifyRewrite(text, text);
        Assert.Contains("<a href=\"mailto:reader@example.com\">reader@example.com</a>", html);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("literal URL text or angle brackets must not split an alias")]
    [Trait("Job", "trap: DYD-2665 literal URL text or angle brackets must not split an alias")]
    [InlineData("`<https://example.com>`", @"\`\<https://example.com>\`")]
    [InlineData("`<reader@example.com>`", @"\`\<reader@example.com>\`")]
    [InlineData(@"\<https://example.com>", @"\\\<https://example.com>")]
    [InlineData("<not a link>", @"\<not a link>")]
    [InlineData("https://example.com", "https://example.com")]
    public void Fix_KeepsLiteralAutolinkLookalikesInTheLabel(string label, string escaped)
    {
        var html = VerifyRewrite($"[[one|{label}]][[two]]", $"[{escaped}](./one.md)[two](./two.md)",
            "./one.md", "./two.md");
        Assert.Contains($"<a href=\"./one.md\">{System.Net.WebUtility.HtmlEncode(label)}</a>", html);
    }

    private string VerifyRewrite(string before, string expected, params string[] destinations)
        => VerifyRewrite(before, expected, destinations.Length, destinations);

    private string VerifyRewrite(string before, string expected, int conversions, params string[] destinations)
    {
        foreach (var name in new[] { "one", "two", "target" })
            _project.Write($"guides/{name}.md", Header + "## Details\r\n");
        var source = _project.Write("guides/source.md", Header + before + "\r\n");
        var initial = DydoCli.RunCombined("check", source);
        var fix = DydoCli.RunCombined("fix", source);
        var actual = File.ReadAllText(source);
        var firstBytes = File.ReadAllBytes(source);
        var check = DydoCli.RunCombined("check", source);
        var stats = DydoCli.RunCombined("graph", "stats");
        var again = DydoCli.RunCombined("fix", source);
        var finalStats = DydoCli.RunCombined("graph", "stats");
        output.WriteLine(initial.Output + fix.Output);
        output.WriteLine("Rewritten Markdown: " + actual[Header.Length..].TrimEnd().Replace("\r\n", "\\r\\n"));
        output.WriteLine(check.Output + stats.Output + again.Output + finalStats.Output);
        output.WriteLine("Second pass: " + File.ReadAllText(source)[Header.Length..].TrimEnd().Replace("\r\n", "\\r\\n"));
        Assert.True(fix.Code == 0, fix.Output);
        Assert.Equal(Header + expected + "\r\n", actual);
        Assert.Equal(Encoding.UTF8.GetBytes(actual), firstBytes);
        Assert.Equal(conversions, initial.Output.Split("Wikilink found:").Length - 1);
        Assert.True(initial.Code == (conversions == 0 ? 0 : 1), initial.Output);
        Assert.Contains($"Fixed {conversions} issues automatically.", fix.Output);
        if (conversions != 0)
            Assert.Contains($"Converted {conversions} wikilinks to relative paths", fix.Output);
        Assert.DoesNotContain("Ambiguous wikilink", fix.Output);
        var rendered = Markdown.Parse(actual[Header.Length..]).Descendants<LinkInline>().Select(l => l.Url).ToArray();
        Assert.Equal(destinations, rendered);

        Assert.True(check.Code == 0, check.Output);
        Assert.True(stats.Code == 0, stats.Output);
        Assert.Contains($", {destinations.Length} internal links", stats.Output);
        Assert.True(finalStats.Code == 0, finalStats.Output);
        Assert.Equal(stats.Output, finalStats.Output);
        foreach (var destination in destinations.GroupBy(url => url.Split('#')[0][2..]))
        {
            var graph = DydoCli.RunCombined("graph", $"guides/{destination.Key}", "--incoming");
            Assert.True(graph.Code == 0, graph.Output);
            Assert.Equal(destination.Count(), graph.Output.Split("guides/source.md:").Length - 1);
        }

        Assert.True(again.Code == 0, again.Output);
        Assert.Contains("Fixed 0 issues automatically.", again.Output);
        Assert.DoesNotContain("Converted", again.Output);
        Assert.DoesNotContain("Ambiguous wikilink", again.Output);
        Assert.Equal(Encoding.UTF8.GetBytes(actual), File.ReadAllBytes(source));
        return Markdown.ToHtml(actual[Header.Length..]);
    }

    public void Dispose() => _project.Dispose();
}
