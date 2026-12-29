namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;

/// <summary><c>dydo survey board</c> and <c>dydo map</c> over one Project, side by side.</summary>
public sealed class BoardAndMapTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public BoardAndMapTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

    [Theory]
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
            Assert.Equal(expected, map[key]);
            var row = Assert.Single(board.Lines, line => line.StartsWith($"  {key} ", StringComparison.Ordinal));
            Assert.Equal(expected, string.Join(" | ", row.Split(" | ").Skip(4)));
        }
    }

    [Fact]
    [Trait("Job", "contract: grilling C C13 (the board and the map share one reader and one computation, so they cannot disagree)")]
    public async Task TheMap_SaysOfEveryOpenTicket_WhatTheBoardSays()
    {
        _board.Add(1, "started").Quiet(1, 300).Add(2, "started").Quiet(2, 300).Under(1, 2).Add(3, "started").Under(2, 3)
            .Add(4).Blocks(4, 1).Add(5, "started").Quiet(5, 180).Add(6, "completed").Closed(6, hours: 20).Under(6, 5)
            .Review(7, "Review DYD-2 and DYD-5", "started").Review(8, "Second look").Related(8, 4).Comment(8, "## PASS")
            .Review(9, "Third look").Related(9, 4).Related(9, 5).Comment(9, "FAIL");

        var map = await MapWorkTests.Work();

        var board = SurveyRun.Run("board", "25acbbb9a90b").Lines.SkipWhile(line => !line.StartsWith("Group", StringComparison.Ordinal))
            .TakeWhile(line => !line.StartsWith("Open shoulds", StringComparison.Ordinal)).Where(line => line.StartsWith("  DYD-", StringComparison.Ordinal))
            .ToDictionary(line => line.Trim().Split(' ')[0], line => string.Join(" | ", line.Split(" | ").Skip(4).Where(OnTheCard).Select(part => part.StartsWith("quiet ", StringComparison.Ordinal) ? "quiet" : part)));
        Assert.Equal(6, board.Count);
        Assert.Contains(board.Values, said => said.Contains("quiet", StringComparison.Ordinal) && said.Contains("now:", StringComparison.Ordinal));
        Assert.All(board, row => Assert.Equal(row.Value, map[row.Key]));

        // The map draws what is inside a ticket and what it waits for from the tickets themselves (DYD-5204).
        static bool OnTheCard(string part) =>
            !part.StartsWith("inside: ", StringComparison.Ordinal) && !part.StartsWith("waits for: ", StringComparison.Ordinal);
    }
}
