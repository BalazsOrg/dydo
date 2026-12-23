namespace DynaDocs.Tests.Merge;

using DynaDocs.Services;
using DynaDocs.Services.Merge;

/// <summary>
/// The commit graph of <see cref="MergeScenario"/>'s fake SHAs, where the head combines cleanly with the target
/// and the PR carries no merge. Cases about the graph itself use real commits (<see cref="RealMerge"/>).
/// </summary>
internal sealed class FakeCommits : ICommitGraph
{
    public void Require(params string[] commits)
    {
    }

    public bool Contains(string tip, string commit) => tip == commit;

    public LoggedCommit? EntryOf(string tip, string head) =>
        new(MergeScenario.MergeSha, [MergeScenario.Tip, MergeScenario.Sha], MergeScenario.Tree, $"Merge pull request #7\n\nTarget-Tip: {MergeScenario.Tip}\n");

    public (string Tree, IReadOnlyList<string> Parents) Read(string commit) =>
        (MergeScenario.Tree, commit == MergeScenario.MergeSha ? [MergeScenario.Tip, MergeScenario.Sha] : [MergeScenario.Tip]);

    public AutomaticMerge Merge(string first, string second) => new(MergeScenario.Tree, [], null);

    public IReadOnlyList<string> Landings(string tip, string branch, string head) => [];

    public IReadOnlyList<LoggedCommit> Brought(string merge) => [];

    public IReadOnlyList<LoggedCommit> Since(string commit, params string[] tips) => [];

    public IReadOnlyList<LoggedCommit> Undoing(string commit, IReadOnlyList<LoggedCommit> later) => [];
}
