namespace DynaDocs.Tests.Merge;

using static MergeScenario;

public abstract class ReviewTicketCase : IDisposable
{
    private protected readonly MergeScenario _s = new();

    public void Dispose()
    {
        _s.Dispose();
        GC.SuppressFinalize(this);
    }

    protected string AssertRefused(string refusal)
    {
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
