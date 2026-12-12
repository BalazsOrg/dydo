namespace DynaDocs.Tests.Survey;

using static DynaDocs.Tests.Map.LinearJson;

public sealed partial class SurveyBoardTests
{
    private const string EntitySignature = "[T3 &middot; reviewer · model](t3-thread://local/reviewer)";
    private const string WrappedFinding = "Blocker: The board&#10;omits the latest round.";
    private const string EncodedThread = "[T3 · reviewer · model](t3-thread&#58;//local/reviewer)";
    private const string MissingIssueKey = "Blocker: No issue key is printed for a completed review.";

    [Theory]
    [InlineData(MissingIssueKey, FailHeading, "FAIL")]
    [InlineData(MissingIssueKey, PinnedPass, "unknown")]
    [InlineData("## Findings\nBlocker: No blocker count appears.", FailHeading, "FAIL")]
    [InlineData("## Findings\n1. **Blocker:** No finding links to its ticket.", PinnedPass, "unknown")]
    [InlineData("## Blockers\n- No blocking issues are displayed even when open.", FailHeading, "FAIL")]
    [InlineData("## Blockers\n1. Zero findings appear after reload.", PinnedPass, "unknown")]
    [InlineData("## Blockers\n- 0 issues returned for an active project.", FailHeading, "FAIL")]
    [InlineData("Blocker: None of the reviews are shown.", PinnedPass, "unknown")]
    [InlineData("Blocker: Nothing is printed on the board.", FailHeading, "FAIL")]
    [InlineData("Blocker: N/A replaces the holder.", PinnedPass, "unknown")]
    [InlineData("Blocker: Not applicable appears for every issue.", FailHeading, "FAIL")]
    [InlineData("Blocker: TODO text leaks into the verdict.", PinnedPass, "unknown")]
    [InlineData("Blocker: TBD — the issue key is missing.", FailHeading, "FAIL")]
    [InlineData("Blocker: No blockers found. The latest round is missing.", PinnedPass, "unknown")]
    [InlineData("Blocker: Nothing to report — except that the board crashes.", FailHeading, "FAIL")]
    [InlineData("Blocker: None at this scope.&#10;The board omits the holder.", PinnedPass, "unknown")]
    [InlineData("## Blockers\n- Nothing to report.\n- No&#10;issue key appears.", FailHeading, "FAIL")]
    [InlineData("## Blockers\n- No blockers found.\n- None of the keys survive.", PinnedPass, "unknown")]
    [InlineData("Blocker: No blockers found.", FailHeading, "unknown")]
    [InlineData("Blocker: Nothing to report.", PinnedPass, "PASS")]
    [InlineData("## Findings\nBlocker: NO blocking ISSUES were found.", PinnedPass, "PASS")]
    [InlineData("## Blockers\n- Zero findings remain.", FailHeading, "unknown")]
    [InlineData("## Blockers\n1. 0 blockers reported in this round.", PinnedPass, "PASS")]
    [InlineData("Blocker: No issue was identified.", FailHeading, "unknown")]
    [InlineData("Blocker: None&#10;reported (at this scope).", PinnedPass, "PASS")]
    [InlineData("Blocker: (No\u00a0blocking issues — found).", FailHeading, "unknown")]
    [InlineData("## Blockers\n- **(Nothing to report.)**", PinnedPass, "PASS")]
    [InlineData("Blocker: None — at this scope!", FailHeading, "unknown")]
    [InlineData("## Blockers\n- N/A.\n- TBD\n- TODO\n- Not\tapplicable.", PinnedPass, "PASS")]
    [InlineData("## Blockers\n- None.\n\n## Shoulds\n- No issue key is printed.", FailHeading, "unknown")]
    [InlineData("Blocker: None. " + Screenshot, PinnedPass, "PASS")]
    [Trait("Job", "trap: DYD-2628 an absence prefix hid a written finding and left a contradictory PASS")]
    public void CompleteAbsenceStatementsAloneAreSkipped(string body, string declaration, string expected)
    {
        ServeReview(Comment($"{declaration}\n\n{body}\n\n{Signature}"));
        var board = Board();
        Assert.True(board.Contains($"review: {expected} DYD-2", StringComparison.Ordinal),
            $"Expected {expected} for DYD-2 in {board}");
    }

    [Theory]
    [InlineData(FailHeading + "\nBlocker:\fMissing input.", "FAIL")]
    [InlineData(PinnedPass + "\nBlocker:\fMissing input.", "unknown")]
    [InlineData(FailHeading + "\nBlocker:\u0085Missing input.", "FAIL")]
    [InlineData(FailHeading + "\nBlocker:\u2028Missing input.", "FAIL")]
    [InlineData(FailHeading + "\nBlocker:\u2029Missing input.", "FAIL")]
    [InlineData(FailHeading + "\nBlocker:\vMissing input.", "FAIL")]
    [InlineData(FailHeading + "\nBlocker:\tMissing input.", "FAIL")]
    [InlineData(FailHeading + "\nBlocker:\rMissing input.", "unknown")]
    [InlineData(FailHeading + "\nBlocker:\nMissing input.", "unknown")]
    [InlineData(FailHeading + "\nBlocker:\r\nMissing input.", "unknown")]
    [InlineData(FailHeading + "\n## Findings\n- Blocker:\fMissing input.", "FAIL")]
    [InlineData(FailHeading + "\n## Findings\fBlockers\n- Missing input.", "unknown")]
    [InlineData(FailHeading + "\n## Findings\rBlockers\n- Missing input.", "FAIL")]
    [InlineData("## PASS\nNotes\u2028Ticket review\n" + Pass, "unknown")]
    [InlineData("## PASS\r\nTicket review\r\n" + Pass, "PASS")]
    [InlineData("## PASS · Ticket review\nNotes\u2029" + Pass, "unknown")]
    [InlineData(PinnedPass + "\nNotes\f" + OtherSignature, "PASS")]
    [InlineData(PinnedPass + "\nNotes\r" + OtherSignature, "unknown")]
    [InlineData(PinnedPass + "\nNotes\u0085FAIL · Ticket review", "PASS")]
    [InlineData(PinnedPass + "\nNotes\r\nFAIL · Ticket review", "unknown")]
    [Trait("Job", "trap: DYD-2623 non-Markdown separators split one source line into multiple verdict fields")]
    public void MarkdownBoundariesPreserveInlineWhitespace(string record, string expected)
    {
        ServeReview(Comment($"{record}\n\n{Signature}"));
        var board = Board();
        Assert.True(board.Contains($"review: {expected} DYD-2", StringComparison.Ordinal),
            $"Expected {expected} for DYD-2 in {board}");
    }

    [Theory]
    [InlineData(EncodedThread, Signature, "FAIL")]
    [InlineData(Signature, EncodedThread, "FAIL")]
    [InlineData("[T3 · reviewer · model](<t3-thread&#x3a;//local/reviewer>)", Signature, "FAIL")]
    [InlineData("[T3 · reviewer · model](t3-thread&colon;//local/reviewer)", Signature, "FAIL")]
    [InlineData("[T3 · reviewer · model](t3-thread:&#47;&#47;local/reviewer)", Signature, "FAIL")]
    [InlineData("[T3 · reviewer · model](t3-thread\\://local/reviewer)", Signature, "FAIL")]
    [InlineData(EncodedThread, OtherSignature, "unknown")]
    [InlineData("Notes\r" + EncodedThread, Signature, "unknown")]
    [InlineData("Notes\n" + EncodedThread, Signature, "unknown")]
    [InlineData("Notes\r\n" + EncodedThread, Signature, "unknown")]
    [InlineData("Notes\f" + Signature, Signature, "unknown")]
    [InlineData("t3-thread&#58;//local/reviewer", Signature, "unknown")]
    [InlineData("[T3 · reviewer · model](t3-thread&amp;#58;//local/reviewer)", Signature, "unknown")]
    [InlineData("[T3 · reviewer · model](t3-thread&#58;//local/reviewer \"example\")", Signature, "unknown")]
    [InlineData("> " + EncodedThread, Signature, "unknown")]
    [InlineData(EncodedThread + " extra", Signature, "unknown")]
    [InlineData("[T3 · reviewer · model](t3-thread://local/reviewer&#10;)", "[T3 · reviewer · model](t3-thread://local/reviewer&#10;)", "unknown")]
    [Trait("Job", "trap: DYD-2623 a literal URL prefilter discarded valid one-line Markdown holder links")]
    public void MarkdownBoundariesUseTheParsedHolderDestination(string holder, string signature, string expected)
    {
        var work = Issue("1", Started);
        var comments = Comment(holder, "2026-02-02T00:00:00Z") + "," + Comment($"{Failure}\n{signature}");
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(Review("2"), comments: comments), relations: Connection(Outgoing("r", "related", work)))));

        var board = Board();
        Assert.True(board.Contains($"review: {expected} DYD-2", StringComparison.Ordinal),
            $"Expected {expected} for DYD-2 in {board}");
    }

    [Theory]
    [InlineData("2026-02-01T00:00:00Z", "FAIL", "reviewer")]
    [InlineData("2026-02-02T00:00:00Z", "unknown", null)]
    [InlineData("2026-02-05T00:00:00Z", "FAIL", "other")]
    [Trait("Job", "trap: DYD-2623 parsed holder links compete by timestamp and only holders at verdict time can sign")]
    public void MarkdownBoundariesResolveHoldersAtTheRelevantTime(string otherTime, string verdict, string? latest)
    {
        var work = Issue("1", Started);
        var holders = Comment(OtherSignature, otherTime) + "," + Comment(EncodedThread, "2026-02-02T00:00:00Z");
        var comments = holders + "," + Comment($"{Failure}\n{Signature}");
        _linear.Serve(_ => IssuesPage(Node(Details(work, comments: holders)) + "," +
            Node(Details(Review("2"), comments: comments), relations: Connection(Outgoing("r", "related", work)))));

        var board = Board();
        var holder = latest is null ? "—" : $"t3-thread://local/{latest}";
        Assert.Contains($"recorded holder: {holder} | review: {verdict} DYD-2", board);
        Assert.Single(_linear.Calls);
    }

    [Theory]
    [InlineData(FailHeading, WrappedFinding, "FAIL")]
    [InlineData(PinnedPass, WrappedFinding, "unknown")]
    [InlineData(FailHeading, "## Findings\n" + WrappedFinding, "FAIL")]
    [InlineData(PinnedPass, "## Findings\n" + WrappedFinding, "unknown")]
    [InlineData(FailHeading, "Blocker: A&#xA;B", "FAIL")]
    [InlineData(FailHeading, "Blocker: A&NewLine;B", "FAIL")]
    [InlineData(FailHeading, "Blocker: A&#13;B", "FAIL")]
    [InlineData(FailHeading, "Blocker: A&#9;B", "FAIL")]
    [InlineData(FailHeading, "Blocker: A&#32;B", "FAIL")]
    [InlineData(FailHeading, "## Findings\n1. **Blocker:** Missing&#10;input.", "FAIL")]
    [InlineData(PinnedPass, "## Findings\n- [Blocker: Missing&#10;input.](https://example.invalid)", "unknown")]
    [InlineData(FailHeading, "Blocker: [Missing&#10;input.](https://example.invalid)", "FAIL")]
    [InlineData(FailHeading, "## " + WrappedFinding, "FAIL")]
    [InlineData(FailHeading, WrappedFinding + "\n---", "FAIL")]
    [InlineData(FailHeading, "## Blockers\n- Blocker: No&#10;blocking issues.", "unknown")]
    [InlineData(PinnedPass, "## Blockers\n- Blocker: None&#10;reported.", "PASS")]
    [InlineData(FailHeading, "Blocker: ...&#10;Missing input.", "FAIL")]
    [InlineData(FailHeading, "Blocker: ...\nMissing input.", "unknown")]
    [InlineData(FailHeading, "Blocker: ...&#10;?!", "unknown")]
    [InlineData(FailHeading, "Blocker: ...&#10;" + Screenshot, "unknown")]
    [InlineData(FailHeading, "## Findings\n- Example\n  " + WrappedFinding, "unknown")]
    [InlineData(PinnedPass, "> " + WrappedFinding + "\n\n`" + WrappedFinding + "`", "PASS")]
    [InlineData(PinnedPass, "Notes&#10;Blocker: Missing input.", "PASS")]
    [InlineData(PinnedPass, "Notes\nBlocker: Missing input.", "unknown")]
    [InlineData(PinnedPass, "Notes&#10;FAIL · Ticket review", "PASS")]
    [InlineData(PinnedPass, "Notes&#10;" + OtherSignature, "PASS")]
    [InlineData("## PASS · Ticket review", "Notes&#10;" + Pass, "unknown")]
    [InlineData(FailHeading, "Block&#10;er: Missing input.", "unknown")]
    [Trait("Job", "trap: DYD-2621 encoded whitespace inside a finding hid a blocker or left a contradictory PASS")]
    public void EncodedWhitespaceStaysInsideTheFinding(string declaration, string body, string expected)
    {
        ServeReview(Comment($"{declaration}\n\n{body}\n\n{Signature}"));
        var board = Board();
        Assert.True(board.Contains($"review: {expected} DYD-2", StringComparison.Ordinal),
            $"Expected {expected} for DYD-2 in {board}");
    }

    [Theory]
    [InlineData("&#10;", " ", "unknown")]
    [InlineData(" ", "&#10;", "unknown")]
    [InlineData("&#32;", "&#32;", "PASS")]
    [Trait("Job", "trap: DYD-2621 handling whitespace in findings must preserve exact proof and signature separators")]
    public void EncodedWhitespaceCannotRelaxTheProofOrSignature(string proofSpace, string labelSpace, string expected)
    {
        var proof = Pass.Replace(" candidate ", $" candidate{proofSpace}", StringComparison.Ordinal);
        var signature = Signature.Replace("T3 ", "T3" + labelSpace, StringComparison.Ordinal);
        ServeReview(Comment($"## PASS · Ticket review\n{proof}\n\n{signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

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
