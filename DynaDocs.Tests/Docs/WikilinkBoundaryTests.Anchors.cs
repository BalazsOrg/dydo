namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;
using Markdig;

public sealed partial class WikilinkBoundaryTests
{
    private const string Anchor = "<a href=\"/original/[[one]]\">\r\nread";
    private const string Open = "<div>\r\n" + Anchor;
    private const string Note = "<hr><!-- note\r\n\r\n";
    private const string Close = " --></a>\r\n</div>";

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a raw HTML block ended before its clickable anchor label")]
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
        VerifyAnchorAndNeighbor(prefix);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("HTML attributes and comments cannot close the label or hide adjacent links")]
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
    [Feature("dydo.docs"), EndToEndTest, Trap("an HTML comment hid a live anchor tag on its closing line")]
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
    [Feature("dydo.docs"), EndToEndTest, Trap("apparent opening and closing tags in comments must leave the middle link live")]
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
    [Feature("dydo.docs"), EndToEndTest, Trap("only live tags in a mixed HTML block delimit the clickable label")]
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
    [Feature("dydo.docs"), EndToEndTest, Trap("HTML comments can outlive a Markdown block boundary")]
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
}
