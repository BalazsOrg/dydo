namespace DynaDocs.Services.Merge;

internal sealed record MergeSources(Func<string, IGitHubApi> GitHub)
{
    public Func<string, ICommitGraph> Commits { get; init; } = Git;

    public Func<IReviewTickets> Reviews { get; init; } = LinearReviewTickets.FromEnvironment;

    public Func<string, IReadOnlyList<string>, DytestReply?> Dytest { get; init; } = DytestProcess.Run;

    public Action<TimeSpan> Wait { get; init; } = Thread.Sleep;

    // QUIRK(DYTEST): its gate cannot measure a lambda in a property's initializer, and so never turns green on one.
    private static ICommitGraph Git(string root) => new GitCommitGraph(root);
}
