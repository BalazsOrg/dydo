namespace DynaDocs.Tests.Survey;

using static DynaDocs.Tests.Map.LinearJson;

public sealed partial class SurveyBoardTests
{
    private const string AngleSignature = "[T3 · reviewer · model](<t3-thread://local/reviewer>)";

    [Theory]
    [InlineData("Review round 6 following review for DYD-10", false)]
    [InlineData("Notes from review of DYD-10", false)]
    [InlineData("Review round 6 for DYD-10", true)]
    [InlineData("DYD-10 review round 6", true)]
    [Trait("Job", "trap: DYD-2598 a later review phrase redirected an ambiguous round and revived an old PASS")]
    public void OnlyADirectSubjectCanDisambiguateLinkedSiblings(string title, bool direct)
    {
        var first = Issue("1", Started);
        var second = Issue("10", Started);
        var older = Node(Details(Review("4"), attachments: Reviewer, comments: SignedPass()),
            Connection(Outgoing("a", "related", first)));
        var newer = Review("5").Replace("Issue 5", title, StringComparison.Ordinal);
        var round = Node(Details(newer, "2026-02-03T00:00:00Z", Reviewer, Comment($"{Failure}\n{Signature}")),
            Connection(Outgoing("b", "related", first) + "," + Outgoing("c", "related", second)));
        _linear.Serve(_ => IssuesPage(string.Join(",", Node(Details(first)), Node(Details(second)), older, round)));

        var board = Board();
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + (direct ? "PASS DYD-4" : "unknown"), board);
        Assert.Matches(@"DYD-10 Issue 10[^\n]*review: " + (direct ? "FAIL DYD-5" : "unknown"), board);
    }

    [Theory]
    [InlineData("- None at this scope.", "unknown")]
    [InlineData("- No blockers found.", "unknown")]
    [InlineData("- No blocking issues found.", "unknown")]
    [InlineData("- Nothing to report.", "unknown")]
    [InlineData("- N/A\n- TBD", "unknown")]
    [InlineData("1. ...\n2. The board omits the latest completed round.", "FAIL")]
    [InlineData("- ...\n- Missing the signed verdict.", "FAIL")]
    [InlineData("- ...\n\n## Shoulds\n- Include an example.", "unknown")]
    [InlineData("- ...\n\n## Nits\n- Blocker: improve the label.", "unknown")]
    [InlineData("1. ...\n   - Nested example only.", "unknown")]
    [InlineData("1. ...\n   - Blocker: nested example only.", "unknown")]
    [Trait("Job", "trap: DYD-2598 only substantive items in the Blockers list establish a finding")]
    public void FindingsBelongToTheirListAndSection(string items, string expected)
    {
        ServeReview(Comment($"## FAIL · Ticket review\n\n## Blockers\n{items}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("`Example only`")]
    [InlineData("``Example `PASS` only``  `more`")]
    [InlineData("`First example\nsecond line`")]
    [Trait("Job", "trap: DYD-2598 a literal-only paragraph hid a genuine signed verdict")]
    public void LiteralOnlyParagraphsBeforeTheVerdictAreIgnored(string example)
    {
        ServeReview(Comment($"{example}\n\n{Failure}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: FAIL DYD-2", Board());
    }

    [Theory]
    [InlineData(AngleSignature, Signature, "FAIL")]
    [InlineData(Signature, AngleSignature, "FAIL")]
    [InlineData(AngleSignature, AngleSignature, "FAIL")]
    [InlineData(AngleSignature + " extra", Signature, "unknown")]
    [InlineData(Signature, AngleSignature + " extra", "unknown")]
    [InlineData(Signature, "> " + AngleSignature, "unknown")]
    [InlineData(Signature, "`" + AngleSignature + "`", "unknown")]
    [InlineData(Signature, "[T3 · reviewer · model](<t3-thread://local/other>)", "unknown")]
    [InlineData(Signature, "[T3 · reviewer · model](<t3-thread://local/reviewer> \"extra\")", "unknown")]
    [InlineData(Signature, "!" + AngleSignature, "unknown")]
    [InlineData(Signature, "t3-thread://local/reviewer", "FAIL")]
    [InlineData("<t3-thread://local/reviewer>", AngleSignature, "FAIL")]
    [Trait("Job", "trap: DYD-2598 whole Markdown holder links use their parsed T3 destination on both records")]
    public void OnlyACompleteHolderLinkCanSignTheVerdict(string holder, string signature, string expected)
    {
        var work = Issue("1", Started);
        var comments = Comment(holder, "2026-02-02T00:00:00Z") + "," + Comment($"{Failure}\n\n{signature}");
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(Review("2"), comments: comments), Connection(Outgoing("a", "related", work)))));

        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2598 a valid angle link cannot resolve conflicting holders at the same time")]
    public void EquivalentLinkSyntaxCannotDecideATiedHolder()
    {
        var work = Issue("1", Started);
        const string time = "2026-02-02T00:00:00Z";
        var comments = string.Join(",", Comment(AngleSignature, time), Comment("t3-thread://local/other", time),
            Comment($"{Failure}\n\n{AngleSignature}"));
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(Review("2"), comments: comments), Connection(Outgoing("a", "related", work)))));

        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }
}
