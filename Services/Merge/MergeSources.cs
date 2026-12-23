namespace DynaDocs.Services.Merge;

/// <summary>Where a merge reads its evidence. The defaults are production's; a test replaces the ones it fakes.</summary>
/// <param name="GitHub">Opens GitHub on origin's host.</param>
internal sealed record MergeSources(Func<string, IGitHubApi> GitHub)
{
    /// <summary>Reads the commits of the checkout at a path.</summary>
    public Func<string, ICommitGraph> Commits { get; init; } = root => new GitCommitGraph(root);

    /// <summary>Reads the Review tickets.</summary>
    public Func<IReviewTickets> Reviews { get; init; } = LinearReviewTickets.FromEnvironment;

    /// <summary>Sleeps between the report's rereads.</summary>
    public Action<TimeSpan> Wait { get; init; } = Thread.Sleep;
}
