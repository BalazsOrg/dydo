namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;
using Markdig;

public sealed partial class WikilinkBoundaryTests
{
    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a Unicode space in script text exposed a literal anchor closer")]
    [Trait("Job", "trap: DYD-2755 a Unicode space in script text exposed a literal anchor closer")]
    [InlineData("\u00a0")]
    [InlineData("\u2003")]
    [InlineData("{U+000B}")]
    [InlineData("{U+0085}")]
    public void Fix_PreservesAnAnchorAroundAnApparentScriptEnd(string separator)
    {
        separator = separator.Replace("{U+000B}", "\u000B").Replace("{U+0085}", "\u0085");
        var sample = $"const sample = \"</script{separator}></a>\";";
        var prefix = $"{Open}\r\n\r\n{Note}<pre>example</pre> --><script>{sample}</script>\r\n\r\n"
            + "[[one]]\r\n\r\n</a>\r\n</div>\r\n\r\n";
        VerifyAnchorAndNeighbor(prefix);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("ignoring real script end tags exposes the anchor label")]
    [Trait("Job", "trap: DYD-2755 ignoring real script end tags exposes the anchor label")]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData("{U+000C}")]
    [InlineData("\r\n")]
    [InlineData(" \t{U+000C}")]
    public void Fix_RecognizesHtmlWhitespaceAtTheScriptEnd(string separator)
    {
        separator = separator.Replace("{U+000C}", "\u000C");
        var prefix = $"{Open}\r\n\r\n[[one]]\r\n\r\n<hr><script>sample</ScRiPt{separator}></a>\r\n</div>\r\n\r\n";
        VerifyAnchorAndNeighbor(prefix);
    }

    private void VerifyAnchorAndNeighbor(string prefix)
    {
        var before = prefix + "[[two]]";
        var original = Markdown.ToHtml(before).TrimEnd();
        Assert.Contains("<a href=\"/original/[[one]]\">", original);
        Assert.Contains("<p>[[one]]</p>", original);
        Assert.EndsWith("<p>[[two]]</p>", original);
        var html = VerifyRewrite(before, prefix + "[two](./two.md)");
        Assert.Equal(original.Replace("[[two]]", "<a href=\"./two.md\">two</a>"), html.TrimEnd());
    }
}
