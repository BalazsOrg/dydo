namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;

/// <summary><c>dydo survey board</c> and <c>dydo map</c> over one Project, side by side.</summary>
public sealed class BoardAndMapTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();
    private readonly LinearBoard _board = new();

    public BoardAndMapTests() => _board.ServeOn(_case.Linear);

    public void Dispose() => _case.Dispose();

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
            .ToDictionary(line => line.Trim().Split(' ')[0], line => string.Join(" | ", line.Split(" | ").Skip(4).Select(part => part.StartsWith("quiet ", StringComparison.Ordinal) ? "quiet" : part)));
        Assert.Equal(6, board.Count);
        Assert.Contains(board.Values, said => said.Contains("quiet", StringComparison.Ordinal) && said.Contains("now:", StringComparison.Ordinal));
        Assert.All(board, row => Assert.Equal(row.Value, map[row.Key]));
    }
}
