namespace DynaDocs.Tests.Merge;

using static MergeScenario;

/// <summary>A PR whose PASS names the Review ticket DYD-9, which a case changes before <c>dydo merge</c> reads it.</summary>
public abstract class ReviewTicketCase : IDisposable
{
    private protected readonly MergeScenario _s = new();

    public void Dispose()
    {
        _s.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Refused with this reason, the same in a dry run and a real one, and nothing is written.</summary>
    protected string AssertRefused(string refusal)
    {
        // Refused twice, the PR is still open the second time.
        _s.GitHub.On("GET", Pulls, FakeGitHub.Reply(200, _s.PullJson));
        var dry = _s.Merge(dryRun: true);
        Assert.True(dry.Exit == 1, $"the dry run was not refused: {dry}");
        var real = _s.Merge();

        Assert.Equal(1, real.Exit);
        Assert.StartsWith("refused: " + refusal, real.Stderr, StringComparison.Ordinal);
        Assert.Equal(real.Stderr, dry.Stderr);
        Assert.Empty(dry.Stdout + real.Stdout);
        Assert.Empty(_s.GitHub.Writes);
        return real.Stderr;
    }
}
