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
