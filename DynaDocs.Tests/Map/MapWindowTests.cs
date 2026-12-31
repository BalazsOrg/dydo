namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;
using Dytest.TestTags;

public sealed class MapWindowTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public MapWindowTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

    private async Task<JsonElement> Graph()
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");
        Assert.True(answer!.Status == HttpStatusCode.OK, answer.Body);
        return answer.Json;
    }

    private static List<string> Keys(JsonElement graph, string list = "issues") =>
        [.. graph.GetProperty(list).EnumerateArray().Select(issue => issue.GetProperty("identifier").GetString()!).Order()];

    private static string Blockers(JsonElement issue) => issue.GetProperty("closedBlockers") is { ValueKind: JsonValueKind.Array } blockers
        ? string.Join(" ", blockers.EnumerateArray().Select(blocker => blocker.GetProperty("identifier").GetString()))
        : "";

    private static List<string> Links(JsonElement graph) =>
        [.. graph.GetProperty("relations").EnumerateArray().Select(r => $"{r.GetProperty("from")}>{r.GetProperty("to")}").Order()];

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Trap("the map lost started children in another Project and could repeat a child reached by a link")]
    [Trait("Job", "trap: DYD-4462, the map lost started children in another Project and could repeat a child reached by a link")]
    public async Task OpenChildrenInAnotherProject_AreExternal_AndRunOnTheirParent()
    {
        _board.Add(1).Add(2, "started", project: LinearJson.InOther).Under(1, 2)
            .Add(3, "backlog", project: LinearJson.InOther).Under(1, 3).Blocks(3, 1)
            .Add(4, "started", project: LinearJson.InOther, archived: true).Under(1, 4)
            .Add(5, "started", project: LinearJson.InOther);

        var graph = await Graph();

        Assert.Equal(["DYD-1"], Keys(graph));
        Assert.Equal(["DYD-2", "DYD-3"], Keys(graph, "external"));
        Assert.Equal("DYD-2", Assert.Single(graph.GetProperty("issues")[0].GetProperty("now").EnumerateArray()).GetProperty("identifier").GetString());
        Assert.Equal(["id-3>id-1"], Links(graph));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Edge("the parent after a full batch has dozens of children in the next Project")]
    [Trait("Job", "edge: DYD-4462, the parent after a full batch has dozens of children in the next Project")]
    public async Task ChildrenInTheNextProject_AreReadInBatches()
    {
        _board.PageSize = 55;
        for (var n = 1; n <= 251; n++)
            _board.Add(n);
        for (var n = 252; n <= 291; n++)
            _board.Add(n, "started", project: LinearJson.InOther).Under(251, n);

        var graph = await Graph();

        Assert.Equal(40, graph.GetProperty("issues")[250].GetProperty("now").GetArrayLength());
        Assert.Equal(40, Keys(graph, "external").Count);
        Assert.Equal(8, _case.Linear.Calls.Count);
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo 4.0.0 S19, S21 (a ticket completed, canceled or marked duplicate in the last 3 days is shown with when it closed; an older one is not)")]
    [Trait("Job", "contract: dydo 4.0.0 S19, S21 (a ticket completed, canceled or marked duplicate in the last 3 days is shown with when it closed; an older one is not)")]
    [InlineData("completed")]
    [InlineData("canceled")]
    [InlineData("duplicate")]
    public async Task AClosedTicket_IsShown_ForThreeDays(string type)
    {
        _board.Add(1).Add(2, type).Closed(2, hours: 71).Add(3, type).Closed(3, hours: 96);

        var graph = await Graph();

        Assert.Equal(["DYD-1", "DYD-2"], Keys(graph));
        var closed = graph.GetProperty("issues")[1].GetProperty("closedAt").GetDateTimeOffset();
        Assert.InRange(DateTimeOffset.UtcNow - closed, TimeSpan.FromHours(71), TimeSpan.FromHours(71.1));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo 4.0.0 S21 (Linear filters on state and completion time, so a Project's old closed tickets are never paged)")]
    [Trait("Job", "contract: dydo 4.0.0 S21 (Linear filters on state and completion time, so a Project's old closed tickets are never paged)")]
    public async Task OldClosedTickets_CostNoRequest()
    {
        _board.Add(1);
        for (var n = 2; n <= 200; n++)
            _board.Add(n, "completed").Closed(n, hours: 96);

        Assert.Equal(["DYD-1"], Keys(await Graph()));
        Assert.Equal(["MapIssues", "ClosedInside"], _case.Linear.Calls.Select(call => call.Operation));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("every closed ticket above a shown one stays, at any depth and however old; nothing else under them does")]
    [Trait("Job", "contract: DYD-3248 Balázs 19 December (every closed ticket above a shown one stays, at any depth and however old; nothing else under them does)")]
    public async Task ClosedTicketsAboveAShownOne_Stay_HoweverOldAndDeep()
    {
        _board.Add(1);
        for (var n = 2; n <= 10; n++)
            _board.Add(n, "completed").Closed(n, hours: 1000).Under(n, n - 1).Add(n + 20, "completed").Closed(n + 20, hours: 1000).Under(n, n + 20);

        var graph = await Graph();

        Assert.Equal(Enumerable.Range(1, 10).Select(n => $"DYD-{n}").Order(), Keys(graph));
        Assert.Equal(
            Enumerable.Range(1, 9).Select(n => $"id-{n + 1}").Append(null),
            graph.GetProperty("issues").EnumerateArray().OrderBy(issue => int.Parse(issue.GetProperty("identifier").GetString()![4..], System.Globalization.CultureInfo.InvariantCulture))
                .Select(issue => issue.GetProperty("parentId").GetString()));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("how much inside a ticket is closed: every closed ticket the map leaves out counts, at any depth, at the nearest one above it that is shown")]
    [Trait("Job", "contract: DYD-5204, point 5 (how much inside a ticket is closed: every closed ticket the map leaves out counts, at any depth, at the nearest one above it that is shown)")]
    public async Task ClosedTicketsTheMapLeavesOut_AreCounted_WhereTheySit()
    {
        _board.Add(1);
        foreach (var (parent, number) in new[] { (1, 2), (2, 3), (3, 4), (5, 6), (1, 7), (1, 8) })
            _board.Add(number, number == 3 ? "canceled" : "completed", project: number == 7 ? LinearJson.InOther : LinearJson.InMap, archived: number == 8)
                .Closed(number, hours: 1000).Under(parent, number);
        _board.Add(5, "completed").Closed(5, hours: 2).Under(1, 5).Add(9, "completed").Closed(9, hours: 1000)
            .Blocks(2, 1).Blocks(4, 1).Blocks(6, 1).Blocks(4, 5).Blocks(9, 1);

        var graph = await Graph();

        Assert.Equal(["DYD-1: 3", "DYD-5: 1"],
            graph.GetProperty("issues").EnumerateArray().Select(issue => $"{issue.GetProperty("identifier")}: {issue.GetProperty("closedInside")}").Order());
        Assert.Equal(["DYD-1: DYD-9", "DYD-5: DYD-4"],
            graph.GetProperty("issues").EnumerateArray().Select(issue => $"{issue.GetProperty("identifier")}: {Blockers(issue)}").Order());
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §5, (the map is one Project's non-archived tickets, so an archived parent or one in another Project is not drawn, nor what is above it)")]
    [Trait("Job", "contract: DR 052 §5, DYD-3248 (the map is one Project's non-archived tickets, so an archived parent or one in another Project is not drawn, nor what is above it)")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AParentTheMapCannotShow_IsLeftOut_WithWhatIsAboveIt(bool archived)
    {
        _board.Add(1).Under(2, 1)
            .Add(2, "completed", project: archived ? LinearJson.InMap : LinearJson.InOther, archived: archived).Closed(2, hours: 1000).Under(3, 2)
            .Add(3, "completed").Closed(3, hours: 1000);

        Assert.Equal(["DYD-1"], Keys(await Graph()));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §5 as DR 070 §12 amends it (a resolved blocker keeps its relation while both ends are shown, in the Project or outside it)")]
    [Trait("Job", "contract: DR 052 §5 as DR 070 §12 amends it (a resolved blocker keeps its relation while both ends are shown, in the Project or outside it)")]
    public async Task ARelation_IsKept_WhileBothEndsAreShown()
    {
        _board.Add(1).Under(5, 1)
            .Add(2, "completed").Closed(2, hours: 48).Blocks(2, 1)
            .Add(3, "completed").Closed(3, hours: 96).Blocks(3, 1)
            .Add(5, "completed").Closed(5, hours: 1000).Blocks(3, 5).Blocks(5, 2)
            .Add(6, "completed", project: LinearJson.InOther).Closed(6, hours: 48).Blocks(6, 1)
            .Add(7, "completed", project: LinearJson.InOther).Closed(7, hours: 96).Blocks(7, 1);

        var graph = await Graph();

        Assert.Equal(["DYD-1", "DYD-2", "DYD-5"], Keys(graph));
        Assert.Equal(["DYD-6"], Keys(graph, "external"));
        Assert.Equal(["id-2>id-1", "id-5>id-2", "id-6>id-1"], Links(graph));
        Assert.Equal(["DYD-1: DYD-3 DYD-7", "DYD-2: ", "DYD-5: DYD-3"],
            graph.GetProperty("issues").EnumerateArray().Select(issue => $"{issue.GetProperty("identifier")}: {Blockers(issue)}").Order());
    }
}
