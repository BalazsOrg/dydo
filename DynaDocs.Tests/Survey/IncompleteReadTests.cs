namespace DynaDocs.Tests.Survey;

using System.Net;
using DynaDocs.Tests.Map;
using Dytest.TestTags;

public sealed class IncompleteReadTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new() { PageSize = 2 };

    public IncompleteReadTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

    private void Overlap(bool once)
    {
        _board.Add(1).Add(2).Add(3).Add(4);
        var repeat = true;
        _case.Linear.Serve(call =>
        {
            var answer = _board.Answer(call);
            if (!repeat || call.Var("after") is null)
                return answer;
            repeat = !once;
            return answer.Replace("id-3", "id-2", StringComparison.Ordinal).Replace("DYD-3", "DYD-2", StringComparison.Ordinal);
        });
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Trap("overlapping pages replace a ticket without changing the count")]
    [Trait("Job", "trap: DYD-5258 overlapping pages replace a ticket without changing the count")]
    [InlineData(true)]
    [InlineData(false)]
    public void PersistentOverlap_PrintsNoPartialSurvey(bool board)
    {
        Overlap(once: false);
        var run = board ? SurveyRun.Run("board", "25acbbb9a90b") : SurveyRun.Run("25acbbb9a90b");

        Assert.Equal(2, run.Code);
        Assert.Empty(run.Stdout);
        Assert.Contains("repeated", run.Stderr);
        Assert.Equal(4, _case.Linear.CallsTo(board ? "BoardIssues" : "ProjectIssues"));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("removing a duplicate cannot recover the displaced ticket")]
    [Trait("Job", "trap: DYD-5258 removing a duplicate cannot recover the displaced ticket")]
    public void ANewRead_ReplacesTheWholeBoard()
    {
        Overlap(once: true);
        var run = SurveyRun.Run("board", "25acbbb9a90b");

        Assert.True(run.Code == 0, run.Stderr);
        Assert.Contains("4 open", run.Stdout);
        for (var n = 1; n <= 4; n++)
            Assert.Single(run.Lines, line => line.StartsWith($"  DYD-{n} ", StringComparison.Ordinal));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("the map can lose a ticket before building its graph")]
    [Trait("Job", "trap: DYD-5258 the map can lose a ticket before building its graph")]
    public async Task PersistentOverlap_ReturnsAnErrorInsteadOfAGraph()
    {
        Overlap(once: false);
        await MapRun.Serve(async browser =>
        {
            var answer = await browser.Graph();
            Assert.Equal(HttpStatusCode.BadGateway, answer.Status);
            Assert.Contains("repeated", answer.Body);
        }, "--no-browser");
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("a ticket archived between the board and history reads must disappear on retry")]
    [Trait("Job", "trap: DYD-5257 a ticket archived between the board and history reads must disappear on retry")]
    public void MissingHistory_RereadsTheProjectFromScratch()
    {
        _board.Add(1, "started").Aged(1, 9).Add(2);
        _case.Linear.Lookup = _ =>
        {
            _board.Add(1, archived: true);
            return LinearJson.LinkedPage();
        };

        var run = SurveyRun.Run("board", "25acbbb9a90b");
        Assert.True(run.Code == 0, run.Stderr);
        Assert.DoesNotContain("DYD-1", run.Stdout);
        Assert.Contains("DYD-2", run.Stdout);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("a missing history result looks like days of silence")]
    [Trait("Job", "trap: DYD-5257 a missing history result looks like days of silence")]
    public void MissingStartedTicket_RefusesTheBoardButEmptyHistoryUsesCreationTime()
    {
        _board.Add(1, "started").Aged(1, 9);
        _case.Linear.Lookup = _ => LinearJson.LinkedPage();
        var missing = SurveyRun.Run("board", "25acbbb9a90b");
        Assert.Equal(2, missing.Code);
        Assert.Empty(missing.Stdout);
        Assert.Contains("history", missing.Stderr);

        _case.Linear.Lookup = _ => LinearJson.LinkedPage("\"id\":\"id-1\",\"history\":{\"nodes\":[]}");
        var empty = SurveyRun.Run("board", "25acbbb9a90b");
        Assert.True(empty.Code == 0, empty.Stderr);
        Assert.Contains("quiet 9d", empty.Stdout);
    }
}
