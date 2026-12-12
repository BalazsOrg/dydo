namespace DynaDocs.Tests.Survey;

using static DynaDocs.Tests.Map.LinearJson;

public sealed partial class SurveyBoardTests
{
    private const string EntitySignature = "[T3 &middot; reviewer · model](t3-thread://local/reviewer)";

    [Theory]
    [InlineData("## PASS\nTicket\n&#120;review\n---\n\n" + Pass, "unknown")]
    [InlineData(FailHeading + "\n## Block&#120;ers\n" + WrongVerdict, "unknown")]
    [InlineData("## PASS\n\\#Ticket\nreview\n---\n\n" + Pass, "unknown")]
    [InlineData("\\# FAIL · Ticket review\n---\n\n" + WrittenBlocker, "unknown")]
    [InlineData("## PASS\nTicket &#x72;eview\n---\n\n" + Pass, "PASS")]
    [InlineData("## PASS\nScope: [Ticket &#120;review](https://example.invalid)\n" + Pass, "unknown")]
    [InlineData("## PASS\nScope: [Ticket review](https://example.invalid)\n" + Pass, "PASS")]
    [InlineData("## PASS\nTicket \\*\\*review\\*\\*\n" + Pass, "unknown")]
    [InlineData("## PASS\n**Ticket review**\n" + Pass, "PASS")]
    [InlineData("## PASS\n&#35;Ticket review\n" + Pass, "unknown")]
    [InlineData("## PASS\nTicket &amp;#114;eview\n" + Pass, "unknown")]
    [InlineData("## F&#120;AIL · Ticket review\n" + WrittenBlocker, "unknown")]
    [InlineData("## F&#65;IL &middot; Ticket review\n" + WrittenBlocker, "FAIL")]
    [InlineData("## \\# FAIL · Ticket review\n" + WrittenBlocker, "unknown")]
    [InlineData("\\*\\*FAIL\\*\\* · Ticket review\n" + WrittenBlocker, "unknown")]
    [InlineData("&#42;&#42;FAIL&#42;&#42; · Ticket review\n" + WrittenBlocker, "unknown")]
    [InlineData("**Verdict:** **FAIL** · **Ticket review**\n" + WrittenBlocker, "FAIL")]
    [InlineData(FailHeading + "\n## Block&#101;rs\n" + WrongVerdict, "FAIL")]
    [InlineData(FailHeading + "\n\\# Blockers\n---\n" + WrongVerdict, "unknown")]
    [InlineData(FailHeading + "\n\\* Blocker: Missing input.", "unknown")]
    [InlineData(FailHeading + "\n&#35; Blocker: Missing input.", "unknown")]
    [InlineData(FailHeading + "\nBlocker\\*\\*: Missing input.", "unknown")]
    [InlineData(FailHeading + "\nBlock&#120;er: Missing input.", "unknown")]
    [InlineData(FailHeading + "\n1. **Block&#101;r:** Missing input.", "FAIL")]
    [InlineData(FailHeading + "\n## Blockers\n- &#120;", "FAIL")]
    [InlineData(FailHeading + "\n## Blockers\n- N&#111;ne.", "unknown")]
    [InlineData(FailHeading + "\n## Block&#96;ers\n" + WrongVerdict, "unknown")]
    [Trait("Job", "trap: DYD-2617 visible text was lost or read as Markdown a second time")]
    public void VisibleMarkdownTextDeterminesTheVerdict(string body, string expected)
    {
        ServeReview(Comment($"{body}\n\n{Signature}"));
        var board = Board();
        Assert.True(board.Contains($"review: {expected} DYD-2", StringComparison.Ordinal),
            $"Expected {expected} for DYD-2 in {board}");
    }

    [Theory]
    [InlineData("c&#120;andidate", "unknown")]
    [InlineData("c&#97;ndidate", "PASS")]
    [InlineData("c\\*\\*andidate", "unknown")]
    [Trait("Job", "trap: DYD-2617 only the displayed candidate and base line can pin a PASS")]
    public void VisibleMarkdownTextMustMatchTheProofLine(string word, string expected)
    {
        var proof = Pass.Replace("candidate", word, StringComparison.Ordinal);
        ServeReview(Comment($"## PASS · Ticket review\n{proof}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData(EntitySignature, "PASS")]
    [InlineData("[T&#120;3 · reviewer · model](t3-thread://local/reviewer)", "unknown")]
    [InlineData("[**T3 · reviewer · model**](t3-thread://local/reviewer)", "unknown")]
    [InlineData("&#120;" + Signature, "unknown")]
    [InlineData(Signature, "PASS")]
    [InlineData(Signature, "PASS", EntitySignature)]
    [InlineData(Signature, "unknown", "[T&#120;3 · reviewer · model](t3-thread://local/reviewer)")]
    [Trait("Job", "trap: DYD-2617 a signature needs a whole link with a plain visible T3 label")]
    public void VisibleMarkdownTextDoesNotReplaceSignatureStructure(string signature, string expected, string holder = Signature)
    {
        var work = Issue("1", Started);
        var comments = Comment(holder, "2026-02-02T00:00:00Z") + "," + Comment($"{PinnedPass}\n\n{signature}");
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(Review("2"), comments: comments), Connection(Outgoing("a", "related", work)))));

        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }
}
