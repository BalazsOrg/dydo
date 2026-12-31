namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;
using Dytest.TestTags;

public sealed class BoardFindingsTests : IDisposable
{
    private const string Thread = "t3-thread://here/one";

    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public BoardFindingsTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

    private static string[] Board()
    {
        var run = SurveyRun.Run("board", "25acbbb9a90b");
        Assert.True(run.Code == 0, $"exit {run.Code}, expected 0: {run.Stderr}");
        return run.Lines;
    }

    private static string[] Findings() =>
        [.. Board().SkipWhile(line => line != "Findings").Skip(1).TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal)).Select(line => line.Trim())];

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Trap("handover prose names the former holder and invents a shared thread")]
    [Trait("Job", "trap: DYD-5051 handover prose names the former holder and invents a shared thread")]
    [InlineData(true)]
    [InlineData(false)]
    public void HandoverProse_IsNotAHolderRecord(bool attached)
    {
        const string title = "T3 · writer · model";
        const string current = "t3-thread://here/new";
        _board.Add(1, "started").Add(2, "started").Attach(2, title, Thread)
            .Comment(1, $"[{title}]({current}) replaces [{title}]({Thread})", minute: 5)
            .Comment(1, $"[{title}](<{current}>) replaces [{title}](<{Thread}>)", minute: 6);
        if (attached)
            _board.Attach(1, title, current);

        Assert.Contains($"recorded holder: {(attached ? current : "—")}", Assert.Single(Board(), line => line.StartsWith("  DYD-1 ", StringComparison.Ordinal)));
        Assert.DoesNotContain(Findings(), line => line.StartsWith("shared-thread", StringComparison.Ordinal));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo 4.0.0 S24, linear-workspace-standard.md Statuses (a sub-ticket in progress and quiet for two hours, or a ticket in progress with no open sub-ticket for two hours, counted from the later of its last change and its latest liveness comment; no other comment counts)")]
    [Trait("Job", "contract: dydo 4.0.0 S24, linear-workspace-standard.md Statuses (a sub-ticket in progress and quiet for two hours, or a ticket in progress with no open sub-ticket for two hours, counted from the later of its last change and its latest liveness comment; no other comment counts)")]
    [InlineData("a ticket quiet 121 minutes", true)]
    [InlineData("a ticket quiet 119 minutes", false)]
    [InlineData("a quiet ticket not started", false)]
    [InlineData("a quiet ticket with an open part", false)]
    [InlineData("a quiet ticket with an open Review", false)]
    [InlineData("a quiet ticket with only a should and a nit under it", true)]
    [InlineData("a quiet sub-ticket with an open part of its own", false)]
    [InlineData("a sub-ticket whose part just closed", false)]
    [InlineData("a quiet ticket with a liveness comment ten minutes ago", false)]
    [InlineData("a quiet ticket with a liveness comment as officers write it", false)]
    [InlineData("a quiet ticket whose liveness comment is older than its last change", true)]
    [InlineData("a quiet ticket with a plain comment ten minutes ago", true)]
    [InlineData("a quiet ticket with a comment about liveness ten minutes ago", true)]
    [InlineData("a quiet ticket with a liveness reply ten minutes ago", true)]
    [InlineData("a sub-ticket under review", false)]
    [InlineData("a Review finished an hour ago", false)]
    [InlineData("a child finished an hour ago", false)]
    public void QuietWork_RaisesLiveness_AfterTwoHours(string of, bool raised)
    {
        _board.Add(1, "started").Quiet(1, of.Contains("119", StringComparison.Ordinal) ? 119 : 121);
        switch (of)
        {
            case "a sub-ticket whose part just closed": _board.Add(2).Under(2, 1).Add(3, "completed").Under(1, 3).Closed(3, 1); break;
            case "a sub-ticket under review": _board.Add(3).Under(3, 1).Review(2, "Review DYD-1", "started"); break;
            case "a Review finished an hour ago": _board.Review(2, "Review DYD-1").Closed(2, 1); break;
            case "a child finished an hour ago": _board.Add(2, "completed").Under(1, 2).Closed(2, 1); break;
            case "a quiet ticket not started": _board.Add(1).Quiet(1, 121); break;
            case "a quiet ticket with an open part": _board.Add(2).Under(1, 2); break;
            case "a quiet ticket with an open Review": _board.Review(2, "Review DYD-1", "started"); break;
            case "a quiet ticket with only a should and a nit under it":
                _board.Add(2, labels: "Bug,should").Under(1, 2).Add(3, labels: "nit").Under(1, 3);
                break;
            case "a quiet sub-ticket with an open part of its own": _board.Add(2, "completed").Under(2, 1).Add(3, "started").Under(1, 3); break;
            case "a quiet ticket with a liveness comment ten minutes ago":
                _board.Comment(1, "liveness 2026-12-23T12:00:00Z: alive", minute: 110);
                break;
            case "a quiet ticket with a liveness comment as officers write it":
                _board.Comment(1, "liveness 2026-12-17 07:10 UTC: record behind. A captain is working on it.", minute: 110);
                break;
            case "a quiet ticket whose liveness comment is older than its last change": _board.Comment(1, "liveness 2026-12-23T12:00:00Z: alive", minute: -60); break;
            case "a quiet ticket with a plain comment ten minutes ago": _board.Comment(1, "Where are you?", minute: 110); break;
            case "a quiet ticket with a comment about liveness ten minutes ago": _board.Comment(1, "liveness fired here, is anyone on it?", minute: 110); break;
            case "a quiet ticket with a liveness reply ten minutes ago": _board.Comment(1, "liveness 2026-12-23T12:00:00Z: alive", minute: 110, reply: true); break;
        }

        Assert.Equal(raised ? ["liveness 1 in progress and quiet for 2 hours or more: DYD-1 2h. Each is marked \"quiet\" on its row."] : ["none"], Findings());
        Assert.Equal(raised, Assert.Single(Board(), line => line.StartsWith("  DYD-1 ", StringComparison.Ordinal)).Contains(" | quiet 2h", StringComparison.Ordinal));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("many quiet tickets are one line: a count, the oldest five, and a mark on every row")]
    [Trait("Job", "contract: DYD-1374 coordinator ruling of 23 December (many quiet tickets are one line: a count, the oldest five, and a mark on every row)")]
    public void ManyQuietTickets_AreOneLine_AndEachRowIsMarked()
    {
        for (var n = 1; n <= 7; n++)
            _board.Add(n, "started").Quiet(n, n * 24 * 60);

        Assert.Equal(
            ["liveness 7 in progress and quiet for 2 hours or more: oldest DYD-7 7d, DYD-6 6d, DYD-5 5d, DYD-4 4d, DYD-3 3d. Each is marked \"quiet\" on its row."],
            Findings());
        Assert.Equal(7, Board().Count(line => line.Contains(" | quiet ", StringComparison.Ordinal)));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo 4.0.0 S23 T14 (open shoulds under a Done parent past 7 days, or past survey.shouldDays in dydo.json)")]
    [Trait("Job", "contract: dydo 4.0.0 S23 T14 (open shoulds under a Done parent past 7 days, or past survey.shouldDays in dydo.json)")]
    [InlineData("completed", 8, null, true)]
    [InlineData("completed", 6, null, false)]
    [InlineData("started", 8, null, false)]
    [InlineData("completed", 6, 5, true)]
    [InlineData("completed", 8, 9, false)]
    public void AnOldShould_UnderADoneParent_IsListed(string parent, int days, int? setting, bool listed)
    {
        if (setting is { } limit)
            File.WriteAllText(Path.Combine(_case.Env.Project, "dydo.json"), $$"""{"survey":{"shouldDays":{{limit}} } }""");
        _board.Add(1, parent).Add(2, labels: "Bug,should").Under(1, 2).Aged(2, days);

        Assert.Equal(
            listed ? [$"old-should 1 open past {setting ?? 7} days under a Done parent: DYD-2 {days}d. Each is marked \"parent Done\" below."] : ["none"],
            Findings());
        Assert.Contains($"  should DYD-2 {days}d Issue 2{(listed ? " | parent Done" : "")}", Board());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo 4.0.0 S23 (one thread link on two open tickets where neither is part of the other)")]
    [Trait("Job", "contract: dydo 4.0.0 S23 (one thread link on two open tickets where neither is part of the other)")]
    [InlineData("1 2", "", "DYD-1, DYD-2")]
    [InlineData("1 3", "", "DYD-1, DYD-3")]
    [InlineData("1 4", "", null)]
    [InlineData("1 2", "2<1", null)]
    [InlineData("1 2", "4<1 2<4", null)]
    [InlineData("1 2 3", "2<1", "DYD-2, DYD-3")]
    [InlineData("1 2 3", "2<1 3<1", "DYD-2, DYD-3")]
    public void OneThread_RecordedOnTwoLanes_IsListed(string held, string parts, string? listed)
    {
        _board.Add(1, "started").Add(2, "started").Add(3).Add(4, "completed");
        foreach (var part in parts.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            _board.Under(part[2] - '0', part[0] - '0');
        foreach (var ticket in held.Split(' '))
            _board.Attach(ticket[0] - '0', "T3 · writer · model", Thread);

        Assert.Equal(
            listed is null ? ["none"] : [$"shared-thread {Thread} is recorded on {listed}, and none of them is part of another"],
            Findings());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo 4.0.0 S23 S14 (a landed Project that still has its spec document)")]
    [Trait("Job", "contract: dydo 4.0.0 S23 S14 (a landed Project that still has its spec document)")]
    [InlineData("completed", "Spec: Map", true)]
    [InlineData("completed", "Grilling A", false)]
    [InlineData("started", "Spec: Map", false)]
    public void ALandedProject_WithASpec_IsListed(string status, string document, bool listed)
    {
        _board.Status = status;
        _board.Documents.Add(document);

        Assert.Equal(listed ? ["spec-left Spec: Map https://linear.app/x/document/spec: the Project is completed"] : ["none"], Findings());
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("configuration.md survey (a dydo.json that cannot be read, or a threshold that is not positive, stops the run, never a silent default)")]
    [Trait("Job", "contract: configuration.md survey (a dydo.json that cannot be read, or a threshold that is not positive, stops the run, never a silent default)")]
    [InlineData("{ not json")]
    [InlineData("""{"survey":{"shouldDays":0}}""")]
    public void AnUnusableConfig_Exits2_BeforeAnyRequest(string config)
    {
        File.WriteAllText(Path.Combine(_case.Env.Project, "dydo.json"), config);

        var run = SurveyRun.Run("board", "25acbbb9a90b");

        Assert.Equal(2, run.Code);
        Assert.Contains("dydo.json", run.Stderr);
        Assert.Empty(run.Stdout);
        Assert.Empty(_case.Linear.Calls);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("Linear wraps the destination of a titled holder link in angle brackets")]
    [Trait("Job", "trap: DYD-5248 Linear wraps the destination of a titled holder link in angle brackets")]
    public void LinearFormattedHolderComment_IdentifiesTheSameThreadAsAnAttachment()
    {
        _board.Add(1, "started").Comment(1, $"[T3 · ticket-captain · model](<{Thread}>)")
            .Add(2, "started").Attach(2, "T3 · writer · model", Thread);

        Assert.Contains(Board(), line => line.StartsWith("  DYD-1 ", StringComparison.Ordinal)
            && line.Contains($"recorded holder: {Thread}", StringComparison.Ordinal));
        Assert.Contains(Findings(), line => line.StartsWith($"shared-thread {Thread} is recorded on DYD-1, DYD-2", StringComparison.Ordinal));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("only distinct newest standalone links can make a holder ambiguous")]
    [Trait("Job", "trap: DYD-5051 only distinct newest standalone links can make a holder ambiguous")]
    public void StandaloneLinks_CountOnceAndRepliesDoNotBreakTies()
    {
        const string title = "T3 · writer · model";
        _board.Add(1, "started").Attach(1, title, "t3-thread://here/old")
            .Comment(1, Thread, minute: 1).Comment(1, $"<{Thread}>", minute: 1)
            .Comment(1, $"[{title}]({Thread})", minute: 1)
            .Comment(1, $"{title} replaces t3-thread://here/old", minute: 2);
        Assert.Contains(Board(), line => line.Contains($"recorded holder: {Thread}", StringComparison.Ordinal));

        _board.Attach(1, title, "t3-thread://here/other", minute: 1).Comment(1, Thread, minute: 3, reply: true);
        Assert.Contains(Board(), line => line.Contains("recorded holder: —", StringComparison.Ordinal));
    }
}
