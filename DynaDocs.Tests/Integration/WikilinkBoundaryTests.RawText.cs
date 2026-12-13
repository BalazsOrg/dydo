namespace DynaDocs.Tests.Integration;

using Markdig;

public sealed partial class WikilinkBoundaryTests
{
    [Theory]
    [Trait("Job", "trap: DYD-2755 a Unicode space in script text exposed a literal anchor closer")]
    [InlineData("\u00a0")]
    [InlineData("\u2003")]
    [InlineData("\v")]
    [InlineData("\u0085")]
    public void Fix_PreservesAnAnchorAroundAnApparentScriptEnd(string separator)
    {
        var sample = $"const sample = \"</script{separator}></a>\";";
        var prefix = $"{Open}\r\n\r\n{Note}<pre>example</pre> --><script>{sample}</script>\r\n\r\n"
            + "[[one]]\r\n\r\n</a>\r\n</div>\r\n\r\n";
        VerifyAnchorAndNeighbor(prefix);
    }

    [Theory]
    [Trait("Job", "trap: DYD-2755 ignoring real script end tags exposes the anchor label")]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData("\f")]
    [InlineData("\r\n")]
    [InlineData(" \t\f")]
    public void Fix_RecognizesHtmlWhitespaceAtTheScriptEnd(string separator)
    {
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
