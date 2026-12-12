namespace DynaDocs.Tests.Survey;

using static DynaDocs.Tests.Map.LinearJson;

public sealed partial class SurveyBoardTests
{
    private const string AngleSignature = "[T3 · reviewer · model](<t3-thread://local/reviewer>)";
    private const string Screenshot = "![Example screenshot](https://example.invalid/screenshot.png)";
    private const string WrittenBlocker = "Blocker: The board omits the latest completed round.";
    private const string OtherSignature = "[T3 · reviewer · model](t3-thread://local/other)";
    private const string FailHeading = "## FAIL · Ticket review";
    private const string PinnedPass = "## PASS · Ticket review\n" + Pass;
    private const string WrongVerdict = "- The board displays the wrong verdict.";

    [Theory]
    [InlineData(FailHeading + "\nNotes from earlier\nBlockers\n--------\n\n" + WrongVerdict, "unknown")]
    [InlineData("## PASS\nPrevious round\nTicket review\n--------\n\n" + Pass, "unknown")]
    [InlineData(FailHeading + "\n\nNotes from earlier\nBlockers\n--------\n\n" + WrongVerdict, "unknown")]
    [InlineData("## PASS\n" + Pass + "\n\nPrevious round\nTicket review\n--------", "unknown")]
    [InlineData("Previous round\nTicket review\n--------\n\n## PASS\n" + Pass, "unknown")]
    [InlineData("## PASS\nPrevious round\n**Ticket review**\n---\n\n" + Pass, "unknown")]
    [InlineData("## PASS\nTicket\nreview\n===\n\n" + Pass, "PASS")]
    [InlineData("Earlier\n**FAIL** · Ticket review\n---\n\n" + WrittenBlocker, "unknown")]
    [InlineData(FailHeading + "\nEarlier\n**Blocker:** Missing input.\n---", "unknown")]
    [InlineData(FailHeading + "\nNotes\n**Blockers**\n===\n\n" + WrongVerdict, "unknown")]
    [InlineData(FailHeading + "\nNotes\n" + WrittenBlocker + "\n---", "unknown")]
    [InlineData("Previous round\nFAIL · Ticket review\n===\n\n" + WrittenBlocker, "unknown")]
    [InlineData("## PASS\nTicket review\nfrom earlier\n===\n\n" + Pass, "unknown")]
    [InlineData("## PASS\nTicket\n`example`\nreview\n---\n\n" + Pass, "unknown")]
    [InlineData("## PASS · Ticket review\nNotes\n" + Pass + "\n---", "unknown")]
    [InlineData("## PASS\nTicket\n**review**\n---\n\n" + Pass, "PASS")]
    [InlineData("**PASS** · Ticket\nreview\n===\n\n" + Pass, "PASS")]
    [InlineData(PinnedPass + "\n\nPrevious result\nFAIL\n---", "PASS")]
    [InlineData(PinnedPass + "\n\nPrevious review\n" + OtherSignature + "\n===", "PASS")]
    [InlineData(FailHeading + "\n**Blockers**\n---\n\n" + WrongVerdict, "FAIL")]
    [InlineData(FailHeading + "\n[Review](https://example.invalid)\nfindings\n===\n\n" + WrittenBlocker, "FAIL")]
    [InlineData(FailHeading + "\n## Blockers\nEarlier\nnotes\n---\n\n" + WrongVerdict, "unknown")]
    [InlineData(FailHeading + "\n## Blockers\n> Earlier\n> notes\n> ---\n\n" + WrongVerdict, "FAIL")]
    [InlineData(PinnedPass + "\n\n~~~\nPrevious round\nFAIL\n===\n~~~", "PASS")]
    [Trait("Job", "trap: DYD-2613 a line inside a Setext heading supplied an independent verdict field")]
    public void SetextHeadingsContributeOneField(string body, string expected)
    {
        ServeReview(Comment($"{body}\n\n{Signature}"));
        var board = Board();
        Assert.True(board.Contains($"review: {expected} DYD-2", StringComparison.Ordinal),
            $"Expected {expected} for DYD-2 in {board}");
    }

    [Theory]
    [InlineData("## Blockers\n" + Pass + "\n" + WrongVerdict, "unknown")]
    [InlineData("## Blockers\n" + Pass + "\n- None.", "PASS")]
    [InlineData("## Blockers\n" + Pass + "\n" + WrittenBlocker, "unknown")]
    [InlineData("## Shoulds\n" + Pass + "\n" + WrittenBlocker, "PASS")]
    [InlineData("## Nits\n" + Pass + "\n- " + WrittenBlocker, "PASS")]
    [InlineData("## Findings\n" + Pass + "\n" + WrittenBlocker, "unknown")]
    [InlineData(Pass + "\n## Blockers\n" + WrongVerdict, "unknown")]
    [InlineData("## Blockers\n" + WrongVerdict + "\n\n" + Pass, "unknown")]
    [InlineData("## Blockers\n- None.\n\n## Shoulds\n" + Pass + "\n" + WrongVerdict, "PASS")]
    [InlineData("## Blockers\n" + Pass + "\n## Nits\n" + WrongVerdict, "PASS")]
    [Trait("Job", "trap: DYD-2610 a PASS proof line reset the section deciding which findings count")]
    public void PassProofPreservesTheCurrentSection(string body, string expected)
    {
        ServeReview(Comment($"## PASS · Ticket review\n{body}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("## Review\nScope: Ticket review\n" + Pass, "PASS")]
    [InlineData("## Review\nScope: Ticket review\n" + Pass + "\n" + WrittenBlocker, "unknown")]
    [InlineData(Pass + "\nTicket review\n## Blockers\n" + WrongVerdict, "unknown")]
    [InlineData(Pass + "\nTicket review\n## Nits\n" + WrittenBlocker, "PASS")]
    [Trait("Job", "trap: DYD-2610 a PASS line used as the declaration starts its own verdict body")]
    public void PassProofCanOpenTheVerdict(string body, string expected)
    {
        ServeReview(Comment($"{body}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData(OtherSignature + "\n---\n\n" + Signature, "PASS")]
    [InlineData("[T3 · earlier review](t3-thread://local/earlier)\n---\n" + Signature, "PASS")]
    [InlineData("t3-thread://local/earlier\n---\n\n" + Signature, "PASS")]
    [InlineData("<t3-thread://local/earlier>\n===\n\n" + Signature, "PASS")]
    [InlineData("## Blockers\n\n" + OtherSignature + "\n---\n\n" + WrongVerdict + "\n\n" + Signature, "PASS")]
    [InlineData("## Blockers\n" + OtherSignature + "\n===\n" + WrongVerdict + "\n\n" + Signature, "PASS")]
    [InlineData("## " + OtherSignature + "\n" + Signature, "PASS")]
    [InlineData("See " + OtherSignature + ".\n" + Signature, "PASS")]
    [InlineData("- " + OtherSignature + "\n\n" + Signature, "PASS")]
    [InlineData("- Related review\n  " + OtherSignature + "\n\n" + Signature, "PASS")]
    [InlineData("1. Earlier round\n" + Signature, "PASS")]
    [InlineData("1. Earlier round\n   " + Signature, "unknown")]
    [InlineData("- " + Signature, "unknown")]
    [InlineData(OtherSignature + "\n\n" + Signature, "unknown")]
    [InlineData(Signature + "\n---", "unknown")]
    [Trait("Job", "trap: DYD-2610 heading and list links are references, only a standalone holder line signs a verdict")]
    public void ThreadLinksRespectTheirMarkdownRole(string ending, string expected)
    {
        var work = Issue("1", Started);
        var comments = Comment(AngleSignature, "2026-02-02T00:00:00Z") + "," + Comment($"{PinnedPass}\n\n{ending}");
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(Review("2"), comments: comments), Connection(Outgoing("a", "related", work)))));

        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData(FailHeading + "\nBlocker: Missing input.\n" + OtherSignature + "\n" + FailHeading)]
    [InlineData(FailHeading + "\n" + Signature + "\n" + Failure)]
    [InlineData(Failure + "\n" + OtherSignature)]
    [InlineData(Failure + "\n<t3-thread://local/other>")]
    [InlineData(Failure + "\n" + Signature)]
    [InlineData(Failure + "\n## FAIL")]
    [InlineData("## FAIL\n" + Failure)]
    [InlineData(Failure + "\nVerdict: PASS")]
    [InlineData(PinnedPass + "\n## FAIL")]
    [InlineData(PinnedPass + "\n## PASS")]
    [InlineData(Pass + "\nTicket review\n## PASS")]
    [InlineData(Failure + "\nScope: Ticket review")]
    [InlineData("Scope: Ticket review\n" + Failure)]
    [InlineData(FailHeading + "\n> " + WrittenBlocker + "\n\n## FAIL")]
    [Trait("Job", "trap: DYD-2605 a single signature cannot authenticate fields from multiple verdict records")]
    public void OneCommentCannotCombineVerdictRecords(string body)
    {
        ServeReview(Comment($"{body}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Theory]
    [InlineData(PinnedPass, "PASS")]
    [InlineData(Pass + "\nScope: Ticket review", "PASS")]
    [InlineData("Scope: Ticket review\nPASS\n" + Pass, "PASS")]
    [InlineData(Failure + "\n\n> ## PASS\n> " + OtherSignature, "FAIL")]
    [InlineData(PinnedPass + "\n\n~~~text\n" + Failure + "\n" + OtherSignature + "\n~~~", "PASS")]
    [InlineData(Failure + "\n\nSee " + OtherSignature + " for the earlier PASS.", "FAIL")]
    [Trait("Job", "trap: DYD-2605 PASS pins, examples and incidental links are not competing records")]
    public void ACompleteRecordMayExplainItsEvidence(string body, string expected)
    {
        ServeReview(Comment($"{body}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData(Failure + "\n## FAIL")]
    [InlineData(FailHeading + "\n> " + WrittenBlocker)]
    [InlineData("## PASS · Ticket review\n" + Pass + "\n" + OtherSignature)]
    [Trait("Job", "trap: DYD-2605 competing declarations in another top-level comment cannot be discarded")]
    public void AmbiguousDeclarationsCannotLeaveAnotherCommentInCharge(string body)
    {
        ServeReview(SignedPass() + "," + Comment($"{body}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Theory]
    [InlineData(FailHeading, "##", "unknown")]
    [InlineData(PinnedPass, "##", "PASS")]
    [InlineData(FailHeading, "### ###", "unknown")]
    [InlineData(PinnedPass, "> ##", "unknown")]
    [InlineData(FailHeading, "```\n##\n```", "FAIL")]
    [Trait("Job", "trap: DYD-2605 even an empty top-level heading ends the Blockers list")]
    public void OnlyDocumentHeadingsEndTheBlockersSection(string declaration, string boundary, string expected)
    {
        ServeReview(Comment($"{declaration}\n\n## Blockers\n\n{boundary}\n\n- Unrelated note.\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("FAIL", "## Findings\n" + WrittenBlocker, "FAIL")]
    [InlineData("PASS", "## Findings\n" + WrittenBlocker, "unknown")]
    [InlineData("FAIL", "## Findings\n- **Blocker:** Missing input.", "FAIL")]
    [InlineData("PASS", "## Findings\n- **Blocker:** Missing input.", "unknown")]
    [InlineData("FAIL", "## Findings\n- Missing input.", "unknown")]
    [InlineData("PASS", "## Findings\n- Missing input.", "PASS")]
    [InlineData("FAIL", "## Blockers\n## " + Screenshot + "\n- Unrelated note.", "unknown")]
    [InlineData("FAIL", "## Blockers\n## `Example`\n- Unrelated note.", "unknown")]
    [InlineData("FAIL", "## Blockers\n- Missing input.", "FAIL")]
    [InlineData("PASS", "## Blockers\n- Missing input.", "unknown")]
    [InlineData("FAIL", "## Nits\n- " + WrittenBlocker, "unknown")]
    [InlineData("PASS", "## Nits\n- " + WrittenBlocker, "PASS")]
    [InlineData("FAIL", "## Findings\n> " + WrittenBlocker, "unknown")]
    [InlineData("PASS", "## Findings\n> " + WrittenBlocker, "PASS")]
    [Trait("Job", "trap: DYD-2601 a written blocker under Findings must establish FAIL and contradict PASS")]
    public void TheSameFindingDecidesFailureAndContradictsPass(string verdict, string findings, string expected)
    {
        var pins = verdict == "PASS" ? Pass : "";
        ServeReview(Comment($"## {verdict} · Ticket review\n\n{pins}\n\n{findings}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("- `Example only`")]
    [InlineData("1. `one` and `two`", "unknown")]
    [InlineData("- " + Screenshot)]
    [InlineData("## ![PASS](https://example.invalid/pass.png)")]
    [InlineData(Screenshot)]
    [InlineData("- Real discussion before a verdict", "unknown")]
    [Trait("Job", "trap: DYD-2601 markup alone cannot turn an example into introductory prose")]
    public void OnlyVisibleProseCanPrecedeAndDisqualifyARecord(string introduction, string expected = "FAIL")
    {
        ServeReview(Comment($"{introduction}\n\n{Failure}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("## Blockers\n- " + Screenshot, "unknown")]
    [InlineData("## Blockers\n- " + Screenshot + " None at this scope.", "unknown")]
    [InlineData("## Blockers\n1. ![**Missing** input](https://example.invalid/x)", "unknown")]
    [InlineData("## Blockers\n- [" + Screenshot + "](https://example.invalid/report)", "unknown")]
    [InlineData("Blocker: " + Screenshot, "unknown")]
    [InlineData("Blo![ck](https://example.invalid/x)er: Missing input.", "unknown")]
    [InlineData("Blo" + Screenshot + "cker: Missing input.", "unknown")]
    [InlineData("Blo<img src='example.png'>cker: Missing input.", "unknown")]
    [InlineData("## Blockers\n- " + Screenshot + "\n- Missing `input`.", "FAIL")]
    [InlineData("Blocker: Missing input. " + Screenshot, "FAIL")]
    [InlineData("## Blockers\n- [Missing input](https://example.invalid/report)", "FAIL")]
    [Trait("Job", "trap: DYD-2601 image descriptions cannot supply findings or join separate text fragments")]
    public void OnlyWrittenFindingsCountBesideImages(string findings, string expected)
    {
        ServeReview(Comment($"## FAIL · Ticket review\n\n{findings}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("## ![FAIL](https://example.invalid/x) · Ticket review\n" + WrittenBlocker)]
    [InlineData("## FAIL · ![Ticket review](https://example.invalid/x)\n" + WrittenBlocker)]
    [InlineData("## PASS · Ticket review\n![" + Pass + "](https://example.invalid/x)")]
    [Trait("Job", "trap: DYD-2601 image text cannot name the verdict, declare scope or pin a candidate")]
    public void ImagesCannotSupplyOtherRecordFields(string body)
    {
        ServeReview(Comment($"{body}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Theory]
    [InlineData("## ")]
    [InlineData("- ")]
    [InlineData("- Example only\n  ")]
    [Trait("Job", "trap: DYD-2601 retaining visible prose must preserve the standalone PASS line requirement")]
    public void NeitherAHeadingNorAListItemCanPinAPass(string marker)
    {
        ServeReview(Comment($"## PASS · Ticket review\n\n{marker}{Pass}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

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
