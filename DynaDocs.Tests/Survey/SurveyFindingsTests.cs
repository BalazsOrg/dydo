namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;
using Dytest.TestTags;
using static DynaDocs.Tests.Map.LinearJson;

public sealed class SurveyFindingsTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public SurveyFindingsTests() => _board.ServeOn(Linear);

    private FakeLinear Linear => _case.Linear;

    public void Dispose() => _case.Dispose();

    private SurveyRun Survey()
    {
        var run = SurveyRun.Run("25acbbb9a90b");
        Assert.True(run.Code == 0, run.Stderr);
        return run;
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("a move during the read duplicated a finding and a canceled target still appeared unblocked")]
    [Trait("Job", "trap: DYD-5054, a move during the read duplicated a finding and a canceled target still appeared unblocked")]
    public void Unblocked_ListsAMovedTicketOnce_AndLeavesOutOneSinceCanceled()
    {
        _board.Add(1, "completed").Add(2, "started").Blocks(1, 2).Add(3, project: InOther).Blocks(1, 3);
        Linear.Serve(call =>
        {
            if (call.Operation == "FreeLinkedIssues")
                _board.Add(2, "started", project: InOther);
            if (call.Operation == "SurveyLinkedIssues")
                _board.Add(3, "canceled", project: InOther);
            return _board.Answer(call);
        });

        Assert.Equal(["DYD-2"], Survey().KeysOf("unblocked"));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey unblocked (open, unassigned, every blocker closed; listed once)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey unblocked (open, unassigned, every blocker closed; listed once)")]
    [InlineData("triage")]
    [InlineData("backlog")]
    [InlineData("unstarted")]
    [InlineData("started")]
    public void AnOpenIssue_WhoseEveryBlockerIsClosed_IsUnblocked_Once(string type)
    {
        _board.Add(1, type).Add(2, "completed").Add(3, "canceled").Add(4, "duplicate")
            .Blocks(2, 1).Blocks(3, 1).Blocks(4, 1).Blocks(2, 1, id: "r-again");

        var run = Survey();

        Assert.Equal(["DYD-1"], run.KeysOf("unblocked"));
        Assert.StartsWith("unblocked DYD-1 Issue 1 — every blocker is closed", run.Findings.Single(l => l.StartsWith("unblocked", StringComparison.Ordinal)));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey unblocked (a linked issue counts; only blockers in the Project's graph are seen)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey unblocked (a linked issue counts; only blockers in the Project's graph are seen)")]
    [InlineData(InOther)]
    [InlineData(NoProject)]
    public void ALinkedIssue_WhoseBlockersInTheGraphAreClosed_IsUnblocked(string project)
    {
        _board.Add(1, "completed").Add(9, "backlog", project: project).Blocks(1, 9)
            .Add(8, "started", "Ada", project: InOther).Blocks(8, 9)
            .Add(2, "started", "Ada").Add(7, project: project).Blocks(1, 7).Blocks(2, 7);

        var run = Survey();

        Assert.Equal(["DYD-9"], run.KeysOf("unblocked"));
        Assert.StartsWith("unblocked DYD-9 Issue 9 — every blocker in the Project's graph is closed", run.Findings.Single());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey unblocked (not while a blocker is open, nor when assigned, closed or only related)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey unblocked (not while a blocker is open, nor when assigned, closed or only related)")]
    [InlineData("one blocker open")]
    [InlineData("assigned")]
    [InlineData("closed itself")]
    [InlineData("only related")]
    public void AnIssueThatIsNotFree_IsNotUnblocked(string why)
    {
        _board.Add(2, "completed");
        switch (why)
        {
            case "one blocker open": _board.Add(1).Add(3, "started", "Ada").Blocks(2, 1).Blocks(3, 1); break;
            case "assigned": _board.Add(1, assignee: "Ada").Blocks(2, 1); break;
            case "closed itself": _board.Add(1, "canceled").Blocks(2, 1); break;
            default: _board.Add(1).Related(2, 1); break;
        }

        Assert.Empty(Survey().KeysOf("unblocked"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("an archived blocker still counted as a blocker (DR 052 §5 drops it with its relation)")]
    [Trait("Job", "trap: an archived blocker still counted as a blocker (DR 052 §5 drops it with its relation)")]
    public void AnArchivedBlocker_IsNoBlocker()
    {
        _board.Add(1).Add(9, "completed", project: InOther, archived: true).Blocks(9, 1);

        var run = Survey();

        Assert.Equal(["pickable DYD-1"], run.Keys);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey pickable (unstarted, unassigned Project issue, no open blocker, not already unblocked)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey pickable (unstarted, unassigned Project issue, no open blocker, not already unblocked)")]
    public void Pickable_IsTheMapsRule_MinusUnblocked()
    {
        _board.Add(1).Add(2).Add(3, "completed").Add(4, "backlog").Add(5).Add(6, "started").Add(7, assignee: "Ada")
            .Add(8, "triage").Add(10, "canceled").Add(11, "duplicate").Add(9, project: InOther)
            .Blocks(3, 2).Blocks(4, 5).Related(1, 9);

        var run = Survey();

        Assert.Equal(["DYD-1"], run.KeysOf("pickable"));
        Assert.Equal(["DYD-2"], run.KeysOf("unblocked"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey uncontracted (unassigned Backlog Project issue, no open blocker; never pickable)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey uncontracted (unassigned Backlog Project issue, no open blocker; never pickable)")]
    public void Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker()
    {
        _board.Add(1, "backlog").Add(2, "backlog").Add(3, "started", "Ada").Add(4, "backlog", "Ada")
            .Add(5, "backlog").Add(6, "completed").Add(8, "triage").Add(9, "backlog", project: InOther)
            .Add(7, "FutureFeature").Blocks(6, 7).Blocks(3, 2).Blocks(6, 5).Blocks(6, 9);

        var run = Survey();

        Assert.DoesNotContain("DYD-7", run.KeysOf("unblocked"));
        Assert.Equal(["DYD-1", "DYD-5"], run.KeysOf("uncontracted"));
        Assert.Contains("uncontracted DYD-1 Issue 1 — Backlog, unassigned, no open blocker", run.Findings);
        Assert.Empty(run.KeysOf("pickable"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey question-no-priority (an open Project issue labelled Question with no priority)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey question-no-priority (an open Project issue labelled Question with no priority)")]
    public void AnOpenQuestion_WithNoPriority_IsListed()
    {
        _board.Add(1, "backlog", "Ada", labels: "Question").Add(2, "backlog", "Ada", labels: "Question", priority: 2)
            .Add(3, "completed", labels: "Question").Add(4, "backlog", "Ada").Add(5, "started", "Ada", labels: "Bug,Question,HITL")
            .Add(6, labels: "Question,AFK")
            .Add(9, "backlog", "Ada", labels: "Question", project: InOther).Add(10, "completed").Blocks(10, 9);

        Assert.Equal(["DYD-1", "DYD-5"], Survey().KeysOf("question-no-priority"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("DR 063 §2 (labels are read as the map reads them, the first ten per issue, so a tenth label counts)")]
    [Trait("Job", "contract: DR 063 §2 (labels are read as the map reads them, the first ten per issue, so a tenth label counts)")]
    public void ATenthLabel_Counts()
    {
        const string nine = "L1,L2,L3,L4,L5,L6,L7,L8,L9";
        _board.Add(1, "backlog", "Ada", labels: nine + ",Question").Add(2, labels: nine + ",Feature").Add(3, labels: "Feature,L2,L3,L4,L5,L6,L7,L8,L9,nit");

        var run = Survey();

        Assert.Equal(["DYD-1"], run.KeysOf("question-no-priority"));
        Assert.Equal(["DYD-2"], run.KeysOf("pickable"));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("pickable and uncontracted offer only captain-held Types, never a nit")]
    [Trait("Job", "contract: DYD-964 and DYD-1704 rulings (pickable and uncontracted offer only captain-held Types, never a nit)")]
    [InlineData("Feature", true)]
    [InlineData("bug", true)]
    [InlineData("Review", true)]
    [InlineData("Enablement", true)]
    [InlineData("Prototype", true)]
    [InlineData("Merge", false)]
    [InlineData("Inquisition", false)]
    [InlineData("Question", false)]
    [InlineData("", false)]
    [InlineData("Feature,nit", false)]
    public void Offers_AreOnlyForCaptainHeldTypes(string labels, bool offered)
    {
        _board.Add(1, labels: labels).Add(2, "backlog", labels: labels);

        var run = Survey();

        Assert.Equal(offered ? ["DYD-1"] : [], run.KeysOf("pickable"));
        Assert.Equal(offered ? ["DYD-2"] : [], run.KeysOf("uncontracted"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("root Inquisitions must be commissioned even when all blockers close")]
    [Trait("Job", "trap: DYD-2947 root Inquisitions must be commissioned even when all blockers close")]
    public void RootInquisitions_AreNeverOffered_ButStillBecomeUnblocked()
    {
        const string round = "Review,Inquisition";
        _board.Add(1, labels: round).Add(2, "backlog", labels: "Review,L2,L3,L4,L5,L6,L7,L8,L9,Inquisition")
            .Add(3, labels: round).Add(4, "backlog", labels: "inquisition,review")
            .Add(5, "completed").Blocks(5, 3).Blocks(5, 4)
            .Add(6, labels: "Bug").Related(6, 1)
            .Add(7, assignee: "Ada", labels: "Bug").Related(7, 1)
            .Add(8, labels: round).Under(7, 8).Add(9, "backlog", labels: round).Under(7, 9);

        Assert.Equal(["pickable DYD-6", "unblocked DYD-3", "unblocked DYD-4"], Survey().Keys);
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Trap("the survey told officers to give continuous lists outcomes")]
    [Trait("Job", "trap: DYD-5464, the survey told officers to give continuous lists outcomes")]
    [InlineData("Papercuts")]
    [InlineData("CI findings")]
    public void ContinuousLists_KeepTicketFindingsWithoutTheOutcomeWarning(string name)
    {
        for (var n = 1; n <= 12; n++)
            _board.Add(n, "started", "Ada");
        _board.Add(13);
        Linear.Serve(call => _board.Answer(call).Replace("\"name\":\"Map\"", $"\"name\":\"{name}\"", StringComparison.Ordinal));

        var run = Survey();
        Assert.StartsWith($"dydo survey {name} ", run.Lines[0]);
        Assert.Single(run.Findings);
        Assert.Equal(["DYD-13"], run.KeysOf("pickable"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("the grouping hint imposed a quota on unrelated outcomes")]
    [Trait("Job", "trap: DYD-5585, the grouping hint imposed a quota on unrelated outcomes")]
    public void TheThirteenthTopLevelTicket_SuggestsCheckingTheGrouping()
    {
        _board.PageSize = 5;
        for (var n = 1; n <= 12; n++)
            _board.Add(n, "started", "Ada");
        _board.Add(13, "completed").Add(14, "started", "Ada").Under(13, 14)
            .Add(15, "started", "Ada").Under(1, 15).Add(16, project: InOther);
        Assert.Empty(Survey().Findings);

        _board.Add(17, "started", "Ada").Under(16, 17);
        var run = Survey();
        Assert.EndsWith("1 findings", run.Lines[0]);
        Assert.Equal(["This Project has 13 open tickets at the top level. Check whether some belong together under one outcome."], run.Findings);
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Trap("ordinary Reviews and sub-reviews inheriting Inquisition scope lose their offers")]
    [Trait("Job", "trap: DYD-2947 ordinary Reviews and sub-reviews inheriting Inquisition scope lose their offers")]
    [InlineData("unstarted", "pickable")]
    [InlineData("backlog", "uncontracted")]
    public void OrdinaryReviewsAndSubReviews_KeepTheirOffers_EvenWhenTheParentRowIsMissing(string type, string offer)
    {
        const string round = "Review,Inquisition";
        _board.Add(1, "started", "Ada", labels: round).Add(99, "started", labels: round, project: InOther)
            .Add(2, type, labels: "Review,Ticket review")
            .Add(3, type, labels: round).Under(1, 3)
            .Add(4, type, labels: round).Under(99, 4)
            .Add(5, type, labels: round + ",nit").Under(1, 5)
            .Add(6, type, labels: round).Under(1, 6).Blocks(1, 6);

        Assert.Equal([$"{offer} DYD-2", $"{offer} DYD-3", $"{offer} DYD-4"], Survey().Keys);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (findings sorted by kind and then key)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (findings sorted by kind and then key)")]
    public void Findings_AreSortedByKind_ThenByKey()
    {
        _board.Add(10, "backlog").Add(9).Add(3, "backlog").Add(2).Add(1, "backlog", "Ada", labels: "Question")
            .Add(12, "completed").Add(11).Blocks(12, 11);

        Assert.Equal(
            ["pickable DYD-2", "pickable DYD-9", "question-no-priority DYD-1", "unblocked DYD-11",
                "uncontracted DYD-3", "uncontracted DYD-10"],
            Survey().Keys);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo 4.0.0 S21 (Linear filters on state, so a Project's closed tickets are never paged; a closed blocker is looked up by id)")]
    [Trait("Job", "contract: dydo 4.0.0 S21 (Linear filters on state, so a Project's closed tickets are never paged; a closed blocker is looked up by id)")]
    public void ClosedTickets_CostNoPage()
    {
        _board.Add(1).Blocks(150, 1).Add(300, "backlog", project: InOther).Blocks(151, 300);
        for (var n = 2; n <= 200; n++)
            _board.Add(n, "completed");

        Assert.Equal(["unblocked DYD-1", "unblocked DYD-300"], Survey().Keys);
        Assert.Equal(["ProjectIssues", "FreeLinkedIssues", "SurveyLinkedIssues"], Linear.Calls.Select(call => call.Operation));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("a ticket outside the Project with more links than one read holds loses the Project's blocker among them")]
    [Trait("Job", "trap: DYD-4189 a ticket outside the Project with more links than one read holds loses the Project's blocker among them")]
    public void ALinkedIssue_WithManyLinks_IsStillUnblocked()
    {
        _board.Add(1, "completed").Add(300, "backlog", project: InOther);
        for (var n = 2; n <= LinearBoard.LinksRead + 1; n++)
            _board.Add(n, "completed", project: InOther).Related(n, 300);
        _board.Blocks(1, 300);

        Assert.Equal(["unblocked DYD-300"], Survey().Keys);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("DR 063 §2 (the survey reads every page of the Project's open tickets, and every page of what blocks one)")]
    [Trait("Job", "contract: DR 063 §2 (the survey reads every page of the Project's open tickets, and every page of what blocks one)")]
    public void TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage()
    {
        _board.PageSize = 2;
        _board.Add(1).Add(2, "started", "Ada").Add(3, "started", "Ada").Add(4, "started", "Ada").Add(5)
            .Add(8, "started", "Ada", project: InOther).Overflowing.Add(1);
        Linear.Serve(call => call.Operation == "IssueIncomingPage"
            ? MorePage("inverseRelations", Connection(Incoming("r-late", "blocks", $"\"id\":\"id-8\",\"project\":{InOther}")))
            : _board.Answer(call));

        var run = Survey();

        Assert.Equal(3, Linear.CallsTo("ProjectIssues"));
        Assert.Equal("id-1", Assert.Single(Linear.Calls, call => call.Operation == "IssueIncomingPage").Var("id"));
        Assert.Equal(["DYD-5"], run.KeysOf("pickable"));
    }
}
