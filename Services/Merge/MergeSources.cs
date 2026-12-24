namespace DynaDocs.Services.Merge;

/// <summary>Where a merge reads its evidence. The defaults are production's; a test replaces the ones it fakes.</summary>
/// <param name="GitHub">Opens GitHub on origin's host.</param>
internal sealed record MergeSources(Func<string, IGitHubApi> GitHub)
{
    /// <summary>Reads the commits of the checkout at a path.</summary>
    public Func<string, ICommitGraph> Commits { get; init; } = Git;

    /// <summary>Reads the Review tickets.</summary>
    public Func<IReviewTickets> Reviews { get; init; } = LinearReviewTickets.FromEnvironment;

    /// <summary>Runs dytest in the checkout at a path with these arguments; null when it is not installed.</summary>
    public Func<string, IReadOnlyList<string>, DytestReply?> Dytest { get; init; } = DytestProcess.Run;

    /// <summary>Sleeps between the report's rereads.</summary>
    public Action<TimeSpan> Wait { get; init; } = Thread.Sleep;

    // Named, since DYTEST's gate cannot measure a lambda in a property's initializer, and so never turns green on one (DYD-4223).
    private static ICommitGraph Git(string root) => new GitCommitGraph(root);
}
