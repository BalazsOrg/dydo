namespace DynaDocs.Tests.Services;

using DynaDocs.Services;

public class MarkdownSummaryTests
{
    private const string Frontmatter = "---\narea: general\n---\n\n";

    private readonly MarkdownParser _parser = new();

    [Theory]
    [InlineData("# Title\n\nSummary.\n\n", "Summary.")]
    [InlineData(Frontmatter + "# Title\n\nSummary.\n\n", "Summary.")]
    [InlineData(Frontmatter + "No title here.\n\n", null)]
    public void LinesOutsideTheSummary_AreNotCopied(string head, string? expected)
    {
        // Coverage instrumentation allocates per executed line, so only the length of the lines may differ.
        var growth = AllocatedWithTail(head, 1_000, expected) - AllocatedWithTail(head, 1, expected);

        Assert.InRange(growth, -1024, 1024);
    }

    private long AllocatedWithTail(string head, int lineLength, string? expected)
    {
        var content = head + string.Concat(Enumerable.Repeat(new string('x', lineLength) + "\n", 100));
        _parser.ExtractSummaryParagraph(content);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var summary = _parser.ExtractSummaryParagraph(content);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(expected, summary);
        return allocated;
    }

    [Theory]
    // Line endings: only LF splits, and a CR survives inside a line but not at its ends.
    [InlineData("# Title\n\nFirst\nsecond\n\nLater", "First second")]
    [InlineData("# Title\r\n\r\nFirst\r\nsecond\r\n\r\nLater", "First second")]
    [InlineData("# Title\n\nFirst\rsecond\n\nLater", "First\rsecond")]
    [InlineData("# Title\r\rFirst", null)]
    // Whitespace around the title, the summary and its lines.
    [InlineData("\n  # Title\n \t \n\n  First  \n\tsecond\t\n \t \nLater", "First second")]
    [InlineData("# Title\nFirst", "First")]
    // Terminators, and the near misses that are not terminators.
    [InlineData("# Title\nFirst\n#tag\nLater", "First")]
    [InlineData("# Title\nFirst\n  ## Next\nLater", "First")]
    [InlineData("# Title\nFirst\n----\nLater", "First")]
    [InlineData("# Title\nFirst\n-- second\n- third", "First -- second - third")]
    // No summary.
    [InlineData("", null)]
    [InlineData("First", null)]
    [InlineData("#Title\n\nFirst", null)]
    [InlineData("# \n\nFirst", null)]
    [InlineData("## Section\n\nFirst", null)]
    [InlineData("# Title", null)]
    [InlineData("# Title\n\n \t\n", null)]
    [InlineData("# Title\n\n## Section\n\nLater", null)]
    [InlineData("# Title\n\n---\n\nLater", null)]
    // The first level-one heading is the title, whatever precedes it.
    [InlineData("Intro\n\n## Section\n# Title\nFirst", "First")]
    public void Summary_IsTheParagraphAfterTheTitle(string content, string? expected) =>
        Assert.Equal(expected, _parser.ExtractSummaryParagraph(content));

    [Theory]
    [InlineData("---\narea: general\n---\n# Title\nFirst", "First")]
    [InlineData("---\r\narea: general\r\n---\r\n\r\n# Title\r\n\r\nFirst\r\n", "First")]
    [InlineData("---\n---\n# Title\nFirst", "First")]
    [InlineData("---\n# Comment\narea: general\n---\n# Title\nFirst", "First")]
    [InlineData("---\n# Comment\narea: general\n---", null)]
    [InlineData("---\n# Unclosed\narea: general", "area: general")]
    [InlineData("----\n# Comment\nFirst\n---\n# Title\nSecond", "First")]
    public void Frontmatter_IsNeverReadForTheTitle(string content, string? expected) =>
        Assert.Equal(expected, _parser.ExtractSummaryParagraph(content));

    [Theory]
    // String prefixes compare by culture, which ignores a soft hyphen; the '#' terminator is ordinal.
    [InlineData("\u00AD# Title\nFirst", "First")]
    [InlineData("# Title\nFirst\n\u00AD---\nLater", "First")]
    [InlineData("# Title\nFirst\n\u00AD## second", "First \u00AD## second")]
    public void Prefixes_KeepTheirComparisonRules(string content, string? expected) =>
        Assert.Equal(expected, _parser.ExtractSummaryParagraph(content));

    [Fact]
    public void NullContent_Throws() =>
        Assert.Throws<NullReferenceException>(() => _parser.ExtractSummaryParagraph(null!));
}
