namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;
using Dytest.TestTags;

public sealed class SurveyBoardTests : IDisposable
{
    private const string Pr = "https://github.com/x/y/pull/7";
    private const string PassLine =
        "PASS - rubric/type: code; candidate d9ce3933d5723aff6a820fbd357bec104a98ccbd; base 0568f03e811ba6c3afccad111fe2800dd2f8716a; review https://linear.app/x/issue/DYD-2";

    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public SurveyBoardTests() => _board.ServeOn(Linear);

    private FakeLinear Linear => _case.Linear;

    public void Dispose() => _case.Dispose();

    private static string[] Board()
    {
        var run = SurveyRun.Run("board", "25acbbb9a90b");
        Assert.True(run.Code == 0, $"exit {run.Code}, expected 0: {run.Stderr}");
        return run.Lines;
    }

    private static string Row(int number) =>
        Assert.Single(Board(), line => line.StartsWith($"  DYD-{number} ", StringComparison.Ordinal));

    private static string? Verdict() =>
        Row(1).Split(" | ").SingleOrDefault(part => part.StartsWith("review: ", StringComparison.Ordinal))?["review: ".Length..];

    private static string[] Under(string heading) =>
        [.. Board().SkipWhile(line => !line.StartsWith(heading, StringComparison.Ordinal)).Skip(1).TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal)).Select(line => line.Trim())];

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("moving an open part to another Project made its parent look quiet")]
    [Trait("Job", "trap: DYD-4462, moving an open part to another Project made its parent look quiet")]
    public void PartsInAnotherProject_CountInsideWithoutJoiningTheBoard()
    {
        _board.Add(1, "started").Quiet(1, 130).Add(2, "started", project: LinearJson.InOther).Under(1, 2)
            .Add(3, "started").Quiet(3, 130).Add(4, "backlog", labels: "Bug,blocker", project: LinearJson.InOther).Under(3, 4)
            .Add(5, "started").Quiet(5, 130).Add(6, labels: "should", project: LinearJson.InOther).Under(5, 6)
            .Add(7, "started").Quiet(7, 130).Add(8, "started").Under(7, 8);

        var lines = Board();

        Assert.EndsWith("5 open", lines[0]);
        Assert.Contains(lines, line => line.Contains("liveness 1 in progress and quiet for 2 hours or more: DYD-5 2h.", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(" | now: DYD-2 Issue 2 | inside: 1 (1 in progress)", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("  DYD-3 ", StringComparison.Ordinal) && line.EndsWith(" | inside: 1 (1 not started)", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(" | now: DYD-8 Issue 8 | inside: 1 (1 in progress)", StringComparison.Ordinal));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("the board counted an active Review as ordinary work after the In Review status retired")]
    [Trait("Job", "trap: DYD-5448, the board counted an active Review as ordinary work after the In Review status retired")]
    public void AStartedReview_CountsAsInReview()
    {
        _board.Add(1).Add(2).Under(1, 2).Review(3, "Review the work", "started").Under(2, 3)
            .Review(4, "Review later", "unstarted").Under(1, 4).Review(5, "Previous review").Under(1, 5);

        Assert.EndsWith(" | inside: 4 (1 closed, 2 in review, 1 not started)", Row(1));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("questions and malformed PR numbers ended genuine requests or invented new ones")]
    [Trait("Job", "trap: DYD-5179, questions and malformed PR numbers ended genuine requests or invented new ones")]
    public void OnlyClickRecordsForOneWholePullRequest_ChangeTheWaitingList()
    {
        const string other = "https://github.com/x/y/pull/12";
        _board.Add(1).Comment(1, $"**Click requested:** [PR]({Pr})")
            .Comment(1, $"Click landed? Is {Pr} still open?", 1)
            .Comment(1, $"Click requested? {other}", 2)
            .Comment(1, $"Click withdrawn: {Pr}", 3, reply: true)
            .Add(2).Comment(2, $"Click requested: {Pr}").Comment(2, $"Click withdrawn: {Pr}oops", 1)
            .Add(3).Comment(3, $"Click requested: {Pr}oops")
            .Add(4).Comment(4, $"Click requested: {Pr} {other}")
            .Add(5).Comment(5, $"Click requested: {Pr}").Comment(5, $"Click requested: {other}")
            .Comment(5, $"Click withdrawn: {Pr}", 1);

        Assert.Equal([
            $"click requested DYD-1 {Pr}",
            "click unknown DYD-2 (a click record does not name exactly one PR)",
            $"click requested DYD-2 {Pr}",
            "click unknown DYD-3 (a click record does not name exactly one PR)",
            "click unknown DYD-4 (a click record does not name exactly one PR)",
            $"click requested DYD-5 {other}",
        ], Under("Waiting on the user"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("the oldest group of related tickets comes first")]
    [Trait("Job", "contract: dydo 4.0.0 S22 (open tickets by group: a parent with its parts, a blocker with what it blocks, a ticket with its open Review)")]
    public void OpenTickets_AreGroupedByWhatTiesThem_OldestGroupFirst()
    {
        _board.Add(1, "started").Add(2).Under(1, 2).Add(3, "backlog").Add(4).Blocks(1, 4)
            .Review(5, "Review DYD-4", "started").Related(5, 4)
            .Add(6, "completed").Add(7, "canceled");

        var lines = Board();

        Assert.Matches(@"^dydo survey board Map \d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ: 5 open$", lines[0]);
        Assert.Equal(["Group DYD-1", "DYD-1", "DYD-2", "DYD-4", "DYD-5", "Group DYD-3", "DYD-3"],
            lines.SkipWhile(line => !line.StartsWith("Group", StringComparison.Ordinal)).TakeWhile(line => !line.StartsWith("Open shoulds", StringComparison.Ordinal))
                .Select(line => line.StartsWith("Group", StringComparison.Ordinal) ? line : line.Trim().Split(' ')[0]));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("active tickets name the holder and work")]
    [Trait("Job", "contract: dydo 4.0.0 S13 S22 (a started ticket shows its state, labels, age, newest thread link and what runs on it; the assignee names no holder)")]
    public void AStartedTicket_ShowsItsHolder_AndWhatRunsOnIt()
    {
        _board.Add(1, "started", "Ada", "Feature,AFK").Aged(1, 3)
            .Attach(1, "T3 · writer · model", "t3-thread://here/old", minute: 1).Attach(1, "PR", Pr, minute: 9)
            .Comment(1, "[T3 · writer · model](t3-thread://here/new)", minute: 2)
            .Comment(1, "Asked t3-thread://here/other about it", minute: 3)
            .Add(2, "started").Under(1, 2).Add(3).Under(1, 3).Review(4, "Review DYD-1, round 2", "started").Related(4, 1);

        Assert.Equal(
            "  DYD-1 Issue 1 | In Progress [Feature, AFK] | 3d | recorded holder: t3-thread://here/new | now: DYD-2 Issue 2 | now: DYD-4 Review DYD-1, round 2 | inside: 2 (1 in progress, 1 not started)",
            Row(1));
        Assert.Contains("| recorded holder: — ", Row(2) + " ");
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("the board shows progress and dependencies")]
    [Trait("Job", "contract: DYD-5204, point 8 (the board says how much is done inside a ticket, at any depth, and what it waits for)")]
    public void ATicket_SaysHowFarItsInsideIs_AndWhatItWaitsFor()
    {
        _board.Add(1, "backlog").Add(2, "backlog").Under(1, 2).Add(3, "started").Under(2, 3).Add(4, "completed").Under(2, 4)
            .Add(5, "completed").Under(1, 5).Add(6).Under(5, 6)
            .Add(7).Add(8, "completed").Add(9, project: LinearJson.InOther).Add(10, "completed", project: LinearJson.InOther)
            .Blocks(7, 1).Blocks(8, 1).Blocks(9, 1).Blocks(10, 1);

        Assert.EndsWith(" | now: DYD-3 Issue 3 | inside: 2 (1 closed, 1 in progress)", Row(2), StringComparison.Ordinal);
        Assert.EndsWith(" | inside: 5 (2 closed, 2 in progress, 1 not started) | waits for: DYD-7, DYD-9", Row(1), StringComparison.Ordinal);
        Assert.DoesNotContain("inside:", Row(7), StringComparison.Ordinal);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("closing a parent hid active work")]
    [Trait("Job", "trap: DYD-5264, a closed ticket with work moving inside it counted as closed on the board and as moving on the map")]
    public void AClosedTicket_CountsAsMoving_WhileWorkInsideItMoves()
    {
        _board.Add(1);
        for (var leaf = 2; leaf <= 7; leaf++)
            _board.Add(leaf).Under(1, leaf);
        _board.Add(8, "canceled").Under(1, 8).Add(9, "completed").Closed(9, hours: 1000).Under(1, 9).Add(10, "started").Under(9, 10)
            .Add(11).Add(12, "canceled").Closed(12, hours: 1000).Under(11, 12).Add(13, "In Review").Under(12, 13)
            .Add(14, "completed").Under(11, 14).Add(15, "completed").Under(14, 15);

        Assert.EndsWith(" | inside: 9 (1 closed, 2 in progress, 6 not started)", Row(1), StringComparison.Ordinal);
        Assert.EndsWith(" | inside: 4 (2 closed, 2 in review)", Row(11), StringComparison.Ordinal);
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("the review comment gives the verdict")]
    [Trait("Job", "contract: dydo 4.0.0 R17 (the Review ticket holds PASS or FAIL; the forms reviewers write)")]
    [InlineData(PassLine, "PASS DYD-2")]
    [InlineData("**PASS** · Independent Ticket review.\n\n" + PassLine, "PASS DYD-2")]
    [InlineData("## Round 1 · PASS with one should\n\n" + PassLine, "PASS DYD-2")]
    [InlineData("## FAIL — 1 blocker, 3 shoulds\n\nThe last round's PASS no longer holds.", "FAIL DYD-2")]
    [InlineData("Scope: Ticket review\r\n\r\n**FAIL**\r\n\r\nBlocker: it breaks.", "FAIL DYD-2")]
    [InlineData("## Rulings\n\nBoth nits need no fix.", "unknown DYD-2")]
    [InlineData("PASS would need another round.", "unknown DYD-2")]
    [InlineData(PassLine + "\n\n## FAIL — 1 blocker", "unknown DYD-2")]
    public void ACompletedReview_GivesTheVerdictItsCommentDeclares(string comment, string verdict)
    {
        _board.Add(1, "started").Review(2, "Review DYD-1").Related(2, 1).Comment(2, comment);

        Assert.Equal(verdict, Verdict());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("the verdict belongs to the reviewed ticket")]
    [Trait("Job", "contract: dydo 4.0.0 R17 (the verdict shows on the ticket the Review judged: named in its title, else its parent, else its one linked ticket)")]
    [InlineData("Review r2: DYD-1 after DYD-3", null, "3", "PASS DYD-2")]
    [InlineData("Review DYD-3 and DYD-1 at d9ce3933", null, "", "PASS DYD-2")]
    [InlineData("Review the fix at d9ce3933", 1, "3,8", "PASS DYD-2")]
    [InlineData("Review the fix at d9ce3933", null, "1", "PASS DYD-2")]
    [InlineData("Review the fix at d9ce3933", null, "1,5,6", "PASS DYD-2")]
    [InlineData("Review the fix at d9ce3933", null, "1,10", "unknown (which round judged it is unclear)")]
    [InlineData("Review DYD-3", 1, "1", null)]
    [InlineData("Review the fix at d9ce3933", null, "1,3", "unknown (which round judged it is unclear)")]
    [InlineData("Read the code", 7, "1", null)]
    public void AVerdict_GoesToTheTicketItsReviewJudged(string title, int? parent, string related, string? verdict)
    {
        _board.Add(1, "started").Add(3).Review(7, "Review the lane", "started")
            .Add(5, "completed", archived: true).Review(6, "Review the lane, called off", "canceled").Add(10, "completed")
            .Add(8, labels: "Bug,blocker").Under(1, 8).Review(2, title).Comment(2, PassLine);
        if (parent is { } above)
            _board.Under(above, 2);
        foreach (var far in related.Split(',', StringSplitOptions.RemoveEmptyEntries))
            _board.Related(2, int.Parse(far, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(verdict, Verdict());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("the latest completed review decides")]
    [Trait("Job", "contract: dydo 4.0.0 R17 (the latest Review's verdict: an older PASS never stands in for a newer round, and a running round leaves the last verdict up)")]
    [InlineData("completed", "## FAIL — 1 blocker", "FAIL DYD-3")]
    [InlineData("completed", "No verdict yet.", "unknown DYD-3")]
    [InlineData("started", "", "PASS DYD-2")]
    public void TheNewestCompletedRound_GivesTheVerdict(string newer, string comment, string verdict)
    {
        _board.Add(1, "started").Review(2, "Review DYD-1").Comment(2, PassLine, minute: 50)
            .Review(3, "Review DYD-1, round 2", newer).Comment(3, comment, minute: 5);

        Assert.Equal(verdict, Verdict());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Trap("a ruling hid a verdict or left a pass in place after an unreadable failure")]
    [Trait("Job", "trap: DYD-5466 and DYD-5522, rulings hid the standing verdict or left a PASS up despite an unreadable FAIL")]
    [InlineData("rulings only", "The nit stands.", "PASS DYD-2")]
    [InlineData("rulings only", "The test FAILED before the fix.", "PASS DYD-2")]
    [InlineData("rulings only", "Result: FAIL, 1 blocker", "unknown DYD-3")]
    [InlineData("rulings only", "- FAIL - 1 blocker", "unknown DYD-3")]
    [InlineData("rulings only", "FAIL 1 blocker", "unknown DYD-3")]
    [InlineData("rulings only", "The nit is a blocker, so this is a FAIL.", "unknown DYD-3")]
    [InlineData("rulings only", "FAIL - 1 blocker", "FAIL DYD-3")]
    [InlineData("rulings only", "PASS\nFAIL", "unknown DYD-3")]
    [InlineData("check the rulings only", "No verdict yet.", "unknown DYD-3")]
    public void RulingsOnly_LeaveTheVerdictUpUnlessTheyDeclareOneOrMentionFail(string purpose, string comment, string expected)
    {
        _board.Add(1).Review(2, "Review DYD-1").Comment(2, PassLine)
            .Review(3, $"Review DYD-1: {purpose}").Comment(3, comment).Comment(3, "FAIL", reply: true);

        Assert.Equal(expected, Verdict());
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Edge("later pages of comments were missed")]
    [Trait("Job", "edge: a verdict or a click record past the comments the first read asks for")]
    public void CommentsPastTheFirstRead_AreRead()
    {
        _board.Add(1, "started").Review(2, "Review DYD-1");
        for (var n = 0; n < LinearBoard.CommentsRead; n++)
            _board.Comment(2, $"Note {n}");
        _board.Comment(2, PassLine);

        Assert.Equal("PASS DYD-2", Verdict());
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("the board lists open shoulds and nits")]
    [Trait("Job", "contract: dydo 4.0.0 S22 (open shoulds with their age, a Done parent's included, and open nits)")]
    public void OpenShouldsAndNits_AreListed()
    {
        _board.Add(1, "completed").Add(2, labels: "Bug,should").Under(1, 2).Aged(2, 3).Add(3, "backlog", labels: "nit")
            .Add(4, "completed", labels: "Bug,should");

        Assert.Equal(["should DYD-2 3d Issue 2", "nit DYD-3 Issue 3"], Under("Open shoulds and nits"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("open HITL tickets wait on the user")]
    [Trait("Job", "contract: dydo 4.0.0 S22 H7 (what waits on the user: open HITL tickets, with a thread link or a visible lack of one)")]
    public void OpenHitlTickets_WaitOnTheUser()
    {
        _board.Add(1, "started", labels: "Question,HITL").Aged(1, 2).Attach(1, "T3 · envoy · model", "t3-thread://here/envoy")
            .Add(2, labels: "Grilling,HITL").Add(3, "completed", labels: "Question,HITL").Add(4, "started", labels: "Feature,AFK");

        Assert.Equal(
            ["HITL DYD-1 2d Issue 1 | In Progress | recorded holder: t3-thread://here/envoy", "HITL DYD-2 0d Issue 2 | Todo | recorded holder: —"],
            Under("Waiting on the user, as recorded in Linear (not verified)"));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("the board keeps each open click request")]
    [Trait("Job", "contract: dydo 4.0.0 S22 H7, DYD-2651 (a click request recorded on the change's ticket is listed with its link until it is withdrawn or landed; a conflicting or incomplete record is unknown)")]
    [InlineData("click requested DYD-1 " + Pr, "Click requested: " + Pr)]
    [InlineData("click requested DYD-1 " + Pr, "**Click requested:** [PR 7](" + Pr + ")\n\nReview DYD-2 passed.")]
    [InlineData("click requested DYD-1 " + Pr, "Click requested: " + Pr, "Click withdrawn: " + Pr, "Click requested: " + Pr)]
    [InlineData(null, "Click requested: " + Pr, "Click landed: " + Pr)]
    [InlineData(null, "He may want a click: " + Pr)]
    [InlineData("click unknown DYD-1 (a click record does not name exactly one PR)", "Click requested on the PR")]
    public void ARecordedClickRequest_IsListed_UntilItEnds(string? listed, params string[] comments)
    {
        _board.Add(1, "started").Attach(1, "PR", Pr);
        for (var n = 0; n < comments.Length; n++)
            _board.Comment(1, comments[n], minute: n);

        Assert.Equal(listed is null ? [] : [listed], Under("Waiting on the user"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("simultaneous conflicting clicks have no verdict")]
    [Trait("Job", "contract: dydo 4.0.0 S22, DYD-2651 (click records that conflict show as unknown, never as a request)")]
    public void ClickRecordsAtTheSameInstant_ThatDisagree_AreUnknown()
    {
        _board.Add(1, "started").Comment(1, "Click requested: " + Pr).Comment(1, "Click landed: " + Pr);

        Assert.Equal([$"click unknown DYD-1 {Pr} (its newest click records conflict)"], Under("Waiting on the user"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("the board always reads current data")]
    [Trait("Job", "contract: dydo 4.0.0 S26, DR 063 §1 (the board reads Linear afresh on every run, only queries it, and writes and keeps nothing)")]
    public void TheBoard_OnlyReads_AfreshEveryTime()
    {
        _board.Add(1, "started");
        var before = _case.Env.Listing();

        Assert.Contains("In Progress", Row(1));
        _board.Add(1);
        Assert.Contains("Todo", Row(1));

        Assert.Equal(["BoardIssues", "LastChanges", "ClosedInside", "BoardIssues", "ClosedInside"], Linear.Calls.Select(call => call.Operation));
        Assert.Equal(before, _case.Env.Listing());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("the board needs exactly one project")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (the board takes exactly one Project; anything else is a usage error, exit 2, before any request)")]
    [InlineData("board")]
    [InlineData("board", "25acbbb9a90b", "25acbbb9a90c")]
    [InlineData("board", "dydo 4.0.0")]
    public void TheBoard_WithoutOneProject_IsAUsageError(params string[] arguments)
    {
        var run = SurveyRun.Run(arguments);

        Assert.Equal(2, run.Code);
        Assert.Contains("Project", run.Stderr);
        Assert.Empty(run.Stdout);
        Assert.Empty(Linear.Calls);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("a partial read cannot make a board")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (a read that fails part way exits 2 and prints no part of a board)")]
    public void AFailurePartWay_PrintsNoBoard()
    {
        _board.Add(1, "started");
        for (var n = 0; n <= LinearBoard.CommentsRead; n++)
            _board.Comment(1, $"Note {n}");
        Linear.Serve(call => call.Operation == "BoardIssues" ? _board.Answer(call) : """{"data":{"issue":null}}""");

        var run = SurveyRun.Run("board", "25acbbb9a90b");

        Assert.Equal(2, run.Code);
        Assert.Contains("ticket id-1", run.Stderr);
        Assert.Empty(run.Stdout);
    }
}
