namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;
using Dytest.TestTags;

public sealed class MapWorkTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public MapWorkTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

    internal static async Task<Dictionary<string, string>> Work()
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");
        Assert.True(answer!.Status == HttpStatusCode.OK, answer.Body);
        return answer.Json.GetProperty("issues").EnumerateArray()
            .ToDictionary(issue => issue.GetProperty("identifier").GetString()!, issue => Described(issue.GetProperty("now")));
    }

    private static string Described(JsonElement now) =>
        now.ValueKind == JsonValueKind.Null
            ? ""
            : string.Join(" | ", now.EnumerateArray().Select(part => $"now: {part.GetProperty("identifier")} {part.GetProperty("title")}"));

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo 4.0.0 S19, DR 070 §12 (a card shows its started sub-tickets and the started Review beside it)")]
    [Trait("Job", "contract: dydo 4.0.0 S19, DR 070 §12 (a card shows its started sub-tickets and the started Review beside it)")]
    public async Task ATicket_SaysWhatRunsOnIt()
    {
        _board.Add(1, "started")
            .Add(2, "started").Under(1, 2).Add(3).Under(1, 3)
            .Review(4, "Review r2: DYD-1", "started")
            .Review(5, "Review DYD-1 round 1").Comment(5, "FAIL - rubric/type: code; one blocker")
            .Add(6);

        Assert.Equal(new Dictionary<string, string>
        {
            ["DYD-1"] = "now: DYD-2 Issue 2 | now: DYD-4 Review r2: DYD-1",
            ["DYD-2"] = "", ["DYD-3"] = "", ["DYD-4"] = "", ["DYD-5"] = "", ["DYD-6"] = "",
        }, await Work());
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 070 §7, §12 (verdicts and quiet work are the board's: the map asks Linear for neither, however many Reviews a Project ever had)")]
    [Trait("Job", "contract: DR 070 §7, §12 (verdicts and quiet work are the board's: the map asks Linear for neither, however many Reviews a Project ever had)")]
    public async Task TheMap_AsksForNoVerdict_AndNoSignOfLife()
    {
        _board.Add(1, "started").Quiet(1, 300);
        for (var n = 1000; n < 1300; n++)
            _board.Review(n, "Review DYD-1").Closed(n, hours: 700).Comment(n, "PASS");

        Assert.Equal(["DYD-1"], (await Work()).Keys);

        Assert.Equal(["MapIssues", "ClosedInside"], _case.Linear.Calls.Select(call => call.Operation));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 070 §12 (a card shows its ticket's due date, in the Project, above a shown ticket and outside the Project; without one it is null)")]
    [Trait("Job", "contract: DR 070 §12, Balázs 30 December 2026 (a card shows its ticket's due date, in the Project, above a shown ticket and outside the Project; without one it is null)")]
    public async Task ATicket_SaysWhenItIsDue()
    {
        _board.Add(1).Due(1, "2027-01-02").Add(2).Add(3, "completed").Closed(3, hours: 900).Due(3, "2026-10-01").Under(3, 2)
            .Add(4, project: LinearJson.InOther).Due(4, "2026-12-24").Blocks(4, 1);
        Answer? answer = null;

        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");

        Assert.Equal(["DYD-1 2027-01-02", "DYD-2 ", "DYD-3 2026-10-01", "DYD-4 2026-12-24"],
            new[] { "issues", "external" }.SelectMany(list => answer!.Json.GetProperty(list).EnumerateArray())
                .Select(issue => $"{issue.GetProperty("identifier")} {issue.GetProperty("dueDate")}").Order());
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Trap("a Project without links, or of Reviews alone, sent Linear an empty id list, which Linear may refuse")]
    [Trait("Job", "trap: a Project without links, or of Reviews alone, sent Linear an empty id list, which Linear may refuse (DYD-4604)")]
    [InlineData("tickets without links", "MapIssues ClosedInside")]
    [InlineData("Reviews alone", "MapIssues ClosedInside")]
    [InlineData("nothing", "MapIssues")]
    public async Task AnEmptyList_IsNeverSent(string shown, string expected)
    {
        if (shown == "tickets without links")
            _board.Add(1).Add(2);
        else if (shown == "Reviews alone")
            _board.Review(1, "Review the release", "unstarted");

        await Work();

        Assert.Equal(expected, string.Join(' ', _case.Linear.Calls.Select(call => call.Operation)));
    }
}
