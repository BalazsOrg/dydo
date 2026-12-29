namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;

/// <summary>
/// What <c>dydo map</c> knows of the work on each ticket: what runs on it now, its latest Review verdict and whether it
/// has gone quiet (dydo 4.0.0 S19, S24; DR 070 §7). The board's own tests hold each rule; these hold that the map
/// answers by the same ones.
/// </summary>
public sealed class MapWorkTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public MapWorkTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

    /// <summary>Each shown ticket's work as <c>now | verdict | quiet</c>, by key; a ticket with none answers "".</summary>
    internal static async Task<Dictionary<string, string>> Work()
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");
        Assert.True(answer!.Status == HttpStatusCode.OK, answer.Body);
        return answer.Json.GetProperty("issues").EnumerateArray()
            .ToDictionary(issue => issue.GetProperty("identifier").GetString()!, issue => Described(issue.GetProperty("work")));
    }

    private static string Described(JsonElement work)
    {
        if (work.ValueKind == JsonValueKind.Null)
            return "";
        var now = work.GetProperty("now").EnumerateArray().Select(part => $"now: {part.GetProperty("identifier")} {part.GetProperty("title")}");
        var verdict = work.GetProperty("verdict").GetString() is { } said ? [$"review: {said}"] : Array.Empty<string>();
        return string.Join(" | ", [.. work.GetProperty("quiet").GetBoolean() ? ["quiet"] : Array.Empty<string>(), .. now, .. verdict]);
    }

    [Fact]
    [Trait("Job", "contract: dydo 4.0.0 S19, DR 070 §7 (a card shows its started sub-tickets and the started Review beside it, and the newest completed Review's verdict, however old and not itself shown)")]
    public async Task ATicket_SaysWhatRunsOnIt_AndItsLatestVerdict()
    {
        _board.Add(1, "started")
            .Add(2, "started").Under(1, 2).Add(3).Under(1, 3)
            .Review(4, "Review r2: DYD-1", "started")
            .Review(5, "Review DYD-1 round 1").Closed(5, hours: 500).Comment(5, "FAIL - rubric/type: code; one blocker")
            .Add(6);

        Assert.Equal(new Dictionary<string, string>
        {
            ["DYD-1"] = "now: DYD-2 Issue 2 | now: DYD-4 Review r2: DYD-1 | review: FAIL DYD-5",
            ["DYD-2"] = "", ["DYD-3"] = "", ["DYD-4"] = "", ["DYD-6"] = "",
        }, await Work());
    }

    [Fact]
    [Trait("Job", "trap: dydo map read every completed Review a Project ever had, so its cost grew with the Project's history (DYD-3873; DR 070 §12)")]
    public async Task OldReviewsOfOtherTickets_CostNothing()
    {
        _board.Add(1).Add(2, "completed").Closed(2, hours: 900)
            .Review(3, "Review DYD-1").Closed(3, hours: 800).Comment(3, "PASS").Review(4, "Review DYD-2").Closed(4, hours: 800);
        Assert.Equal("review: PASS DYD-3", (await Work())["DYD-1"]);
        var few = _case.Linear.Calls.Count;

        // DYD-1000 to DYD-1299 judge DYD-2. DYD-1300 to DYD-1599 judge those, whose keys hold DYD-1's; DYD-5 is a seat that names it.
        _board.Review(5, "Seat A of DYD-1").Under(4, 5).Closed(5, hours: 800);
        for (var n = 1000; n < 1300; n++)
            _board.Review(n, "Review DYD-2").Closed(n, hours: 700).Review(n + 300, $"Review DYD-{n}").Closed(n + 300, hours: 700).Comment(n + 300, "FAIL");
        Assert.Equal("review: PASS DYD-3", (await Work())["DYD-1"]);

        Assert.Equal(["MapIssues", "MapReviewsOf", "MapOlderReviews", "ClosedInside"], _case.Linear.Calls.Skip(few).Select(call => call.Operation));
        Assert.All(_case.Linear.Calls.Where(call => call.Operation == "MapOlderReviews"), call => Assert.Contains("""{ id: { in: ["id-3"] } }""", call.Query, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Job", "trap: the older Reviews are asked for 100 tickets at a time, and a ticket past the first 100 would lose its verdict unseen (DYD-4604)")]
    public async Task EveryShownTicket_KeepsItsOldVerdict_PastTheFirstHundred()
    {
        // Keys of one length: the first hundred would find a later ticket's Review by a shorter key that its key opens with.
        for (var n = 100; n < 350; n++)
            _board.Add(n);
        foreach (var n in new[] { 100, 249, 349 })
            _board.Review(1000 + n, $"Review DYD-{n}").Closed(1000 + n, hours: 800).Comment(1000 + n, "PASS");

        var judged = (await Work()).Where(ticket => ticket.Value.Length > 0).OrderBy(ticket => ticket.Value, StringComparer.Ordinal).Select(ticket => $"{ticket.Key} {ticket.Value}");

        Assert.Equal(["DYD-100 review: PASS DYD-1100", "DYD-249 review: PASS DYD-1249", "DYD-349 review: PASS DYD-1349"], judged);
    }

    [Theory]
    [Trait("Job", "trap: a Project without links, or of Reviews alone, sent Linear an empty id list, which Linear may refuse (DYD-4604)")]
    [InlineData("tickets without links", "MapIssues MapReviewsOf ClosedInside")]
    [InlineData("Reviews alone", "MapIssues MapReviewsOf ClosedInside")]
    [InlineData("nothing", "MapIssues")]
    public async Task AnEmptyList_IsNeverSent(string shown, string expected)
    {
        if (shown == "tickets without links")
            _board.Add(1).Add(2);
        else if (shown == "Reviews alone")
            _board.Review(1, "Review the release", "unstarted");

        // The fake Linear refuses a query that filters on an empty list.
        await Work();

        Assert.Equal(expected, string.Join(' ', _case.Linear.Calls.Select(call => call.Operation)));
    }

    [Theory]
    [Trait("Job", "contract: dydo 4.0.0 S19, dydo-commands-linear.md Board, Which ticket a Review judged (a card's verdict is that of its newest completed Review however old, whether its title, its parent or its one link names the ticket)")]
    [InlineData("named beside another", "FAIL DYD-9")]
    [InlineData("named by its number alone", "FAIL DYD-9")]
    [InlineData("inside a range", "FAIL DYD-9")]
    [InlineData("inside a range in words", "FAIL DYD-9")]
    [InlineData("under it", "FAIL DYD-9")]
    [InlineData("under it, naming another", "PASS DYD-8")]
    [InlineData("linked to it", "FAIL DYD-9")]
    [InlineData("linked from it", "FAIL DYD-9")]
    [InlineData("linked to two", "unknown (which round judged it is unclear)")]
    [InlineData("linked to it and to an older Review", "FAIL DYD-9")]
    public async Task TheLatestVerdict_Stands_HoweverOldItsReviewIs(string placed, string expected)
    {
        _board.Add(1).Add(2, "completed").Closed(2, hours: 900)
            .Review(8, "Review DYD-1").Closed(8, hours: 800).Comment(8, "PASS")
            .Review(9, placed switch
            {
                "named beside another" => "Review r2: DYD-2 and DYD-1", "under it, naming another" => "Review DYD-2",
                "named by its number alone" => "Review DYD-2, 1: both", "inside a range" => "Review DYD-0–DYD-2", "inside a range in words" => "Review DYD-0 to DYD-2",
                _ => "Second look",
            })
            .Closed(9, hours: 700).Comment(9, "FAIL");
        switch (placed)
        {
            case "under it" or "under it, naming another": _board.Under(1, 9); break;
            case "linked to it": _board.Related(9, 1); break;
            case "linked from it": _board.Related(1, 9); break;
            case "linked to two": _board.Related(9, 1).Related(9, 2); break;
            case "linked to it and to an older Review": _board.Related(9, 1).Related(9, 8); break;
        }

        Assert.Equal($"review: {expected}", (await Work())["DYD-1"]);
    }

    [Theory]
    [Trait("Job", "contract: dydo 4.0.0 S24 (a sub-ticket in progress is quiet after two hours, and a later liveness comment silences it; a plain comment or a reply does not)")]
    [InlineData(119, null, "")]
    [InlineData(121, null, "quiet")]
    [InlineData(121, "liveness 2026-12-23T12:00:00Z: alive", "")]
    [InlineData(121, "Where are you?", "quiet")]
    [InlineData(121, "reply: liveness 2026-12-23T12:00:00Z: alive", "quiet")]
    public async Task ASubTicket_IsQuiet_AfterTwoHoursWithoutASign(int minutes, string? comment, string expected)
    {
        _board.Add(1).Add(2, "started").Under(1, 2).Quiet(2, minutes);
        if (comment is not null)
            _board.Comment(2, comment.Replace("reply: ", "", StringComparison.Ordinal), minute: 110, reply: comment.StartsWith("reply: ", StringComparison.Ordinal));

        Assert.Equal(expected, (await Work())["DYD-2"]);
    }
}
