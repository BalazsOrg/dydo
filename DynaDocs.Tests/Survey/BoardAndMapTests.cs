namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;
using Dytest.TestTags;

public sealed class BoardAndMapTests : IDisposable
{
    private const string PassInCode =
        "`PASS - rubric/type: code; candidate d9ce3933d5723aff6a820fbd357bec104a98ccbd; " +
        "base 0568f03e811ba6c3afccad111fe2800dd2f8716a; review https://linear.app/x/issue/DYD-2`";

    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public BoardAndMapTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md, the part of a Review title before its explanation names the tickets it judges; trap:, a list with ', and', 'with' or a range kept an old PASS on its last ticket")]
    [Trait("Job", "contract: dydo-commands-linear.md, the part of a Review title before its explanation names the tickets it judges; trap: DYD-5075 and DYD-5106, a list with ', and', 'with' or a range kept an old PASS on its last ticket")]
    [InlineData("DYD-1, DYD-2, and DYD-3 after DYD-6", "completed")]
    [InlineData("DYD-1, DYD-2 and DYD-3 after DYD-6", "completed")]
    [InlineData("DYD-1, DYD-2, and DYD-3 after DYD-6", "started")]
    [InlineData("DYD-1, DYD-2 with DYD-3: the fixes of DYD-6", "completed")]
    [InlineData("DYD-1–DYD-3: three fixes", "completed")]
    [InlineData("DYD-1 through DYD-3", "completed")]
    [InlineData("DYD-1, DYD-2, and DYD-30 with DYD-3: four fixes", "completed")]
    [InlineData("of DYD-1, 2 and 3: DYD-6 stays out", "started")]
    public async Task EveryTicketInTheNamedPart_GetsTheRound_AndNoneInTheExplanation(string subjects, string state)
    {
        var title = $"Review {subjects}";
        _board.Add(1).Add(2).Add(3).Add(6).Add(30)
            .Review(4, "Review DYD-3").Comment(4, "PASS")
            .Review(5, title, state).Related(5, 3);
        if (state == "completed")
            _board.Comment(5, "FAIL");

        var map = await MapWorkTests.Work();
        var board = SurveyRun.Run("board", "25acbbb9a90b");
        Assert.True(board.Code == 0, board.Stderr);

        var current = state == "completed" ? "review: FAIL DYD-5" : $"now: DYD-5 {title}";
        Check(1, current);
        Check(2, current);
        Check(3, state == "completed" ? current : $"{current} | review: PASS DYD-4");
        Check(6, "");

        void Check(int number, string expected)
        {
            var key = $"DYD-{number}";
            Assert.Equal(state == "completed" || number == 6 ? "" : current, map[key]);
            var row = Assert.Single(board.Lines, line => line.StartsWith($"  {key} ", StringComparison.Ordinal));
            Assert.Equal(expected, string.Join(" | ", row.Split(" | ").Skip(4)));
        }
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("grilling C C13 (the board and the map share one computation of what runs on a ticket, so they cannot disagree)")]
    [Trait("Job", "contract: grilling C C13 (the board and the map share one computation of what runs on a ticket, so they cannot disagree)")]
    public async Task TheMap_SaysOfEveryOpenTicket_WhatTheBoardSays()
    {
        _board.Add(1, "started").Quiet(1, 300).Add(2, "started").Quiet(2, 300).Under(1, 2).Add(3, "started").Under(2, 3)
            .Add(4).Blocks(4, 1).Add(5, "started").Quiet(5, 180).Add(6, "completed").Closed(6, hours: 20).Under(6, 5)
            .Review(7, "Review DYD-5", "started").Review(8, "Second look").Related(8, 4).Comment(8, "## PASS")
            .Review(9, "Third look").Related(9, 4).Related(9, 5).Comment(9, "FAIL");

        var map = await MapWorkTests.Work();

        var board = SurveyRun.Run("board", "25acbbb9a90b").Lines.SkipWhile(line => !line.StartsWith("Group", StringComparison.Ordinal))
            .TakeWhile(line => !line.StartsWith("Open shoulds", StringComparison.Ordinal)).Where(line => line.StartsWith("  DYD-", StringComparison.Ordinal))
            .ToDictionary(line => line.Trim().Split(' ')[0], line => string.Join(" | ", line.Split(" | ").Skip(4).Where(part => part.StartsWith("now: ", StringComparison.Ordinal))));
        Assert.Equal(6, board.Count);
        Assert.Equal("now: DYD-3 Issue 3", board["DYD-2"]);
        Assert.Equal("now: DYD-7 Review DYD-5", board["DYD-5"]);
        Assert.All(board, row => Assert.Equal(row.Value, map[row.Key]));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Trap("the board missed a verdict set as code or headed Verdict, round 1")]
    [Trait("Job", "trap: DYD-4463, the board missed a verdict set as code or headed Verdict, round 1")]
    [InlineData("Scope: Ticket review\r\n  " + PassInCode + "\r\nNo blockers.", "PASS")]
    [InlineData("`FAIL - 1 blocker`", "FAIL")]
    [InlineData("## Verdict, round 1: PASS", "PASS")]
    [InlineData("## Verdict, round 2: **FAIL**", "FAIL")]
    [InlineData("**Verdict, round 2:** FAIL\n" + PassInCode, "unknown")]
    [InlineData("**Verdict, round 2**: FAIL\n" + PassInCode, "unknown")]
    [InlineData("## Verdict, round 2 — FAIL\n" + PassInCode, "unknown")]
    [InlineData("## Verdict, round 2 · FAIL\n" + PassInCode, "unknown")]
    [InlineData("## Verdict, round 2: `FAIL`\n" + PassInCode, "unknown")]
    [InlineData("**Verdict**: FAIL\n" + PassInCode, "unknown")]
    [InlineData("## Verdict — FAIL\n" + PassInCode, "unknown")]
    [InlineData("## Verdict, round 2: `FAIL`", "FAIL")]
    [InlineData("**Verdict, round 2**: FAIL", "FAIL")]
    [InlineData("## Verdict — FAIL", "FAIL")]
    [InlineData("## Verdict, round 2: `FAIL` was the last result.", "unknown")]
    [InlineData("## Verdict: PASS", "PASS")]
    [InlineData("PASS", "PASS")]
    [InlineData("FAIL", "FAIL")]
    [InlineData("`PASS`\n## Verdict, round 2: PASS", "PASS")]
    [InlineData("PASS\n`FAIL - 1 blocker`", "unknown")]
    [InlineData("I would say **FAIL** here.", "unknown")]
    [InlineData("`PASS would need another round.`", "unknown")]
    [InlineData("`FAIL - 1 blocker` was the previous verdict.", "unknown")]
    [InlineData("## Verdict, round 2: `FAIL` — 1 blocker\n" + PassInCode, "unknown")]
    [InlineData("## Verdict, round 2: **`FAIL`**\n" + PassInCode, "unknown")]
    [InlineData("## Verdict, round 2: `FAIL` (1 blocker)\n" + PassInCode, "unknown")]
    [InlineData("## Verdict, round 2: `FAIL` (1 blocker)", "FAIL")]
    [InlineData("`PASS` would need another round.", "unknown")]
    [InlineData("`FAIL - 1 blocker", "unknown")]
    public void TheBoardShowsOnlyTheVerdictDeclaredOutsideReplies(string comment, string verdict)
    {
        _board.Add(1).Review(2, "Review DYD-1").Comment(2, comment).Comment(2, "`FAIL - 1 blocker`", reply: true);

        AssertVerdictOnTheBoard($"review: {verdict} DYD-2");
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("reading only one of two conflicting declarations gives an old Review a definite verdict")]
    [Trait("Job", "trap: DYD-4463, reading only one of two conflicting declarations gives an old Review a definite verdict")]
    public void AnOlderReview_WithConflictingComments_HasAnUnknownVerdict()
    {
        _board.Add(1).Review(2, "Review DYD-1").Closed(2, hours: 500)
            .Comment(2, "## Verdict, round 2: FAIL")
            .Comment(2, PassInCode, minute: 1);

        AssertVerdictOnTheBoard("review: unknown DYD-2");
    }

    private static void AssertVerdictOnTheBoard(string expected)
    {
        var board = SurveyRun.Run("board", "25acbbb9a90b");
        Assert.True(board.Code == 0, board.Stderr);

        var row = Assert.Single(board.Lines, line => line.StartsWith("  DYD-1 ", StringComparison.Ordinal));
        Assert.Equal(expected, string.Join(" | ", row.Split(" | ").Skip(4)));
    }
}
