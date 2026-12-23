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

    public IReadOnlyList<string> LandedFrom(string tip, string branch) => [];

    public IReadOnlyList<(string Revert, string Reverted)> RevertsSince(string landing, string tip, string other) => [];

    public string? LandingOf(string tip, int pullRequest, string head) => MergeScenario.MergeSha;

    public string Message(string commit) => $"Merge pull request #7\n\nTarget-Tip: {MergeScenario.Tip}\n";

    public (string Tree, IReadOnlyList<string> Parents) Read(string commit) =>
        (MergeScenario.Tree, commit == MergeScenario.MergeSha ? [MergeScenario.Tip, MergeScenario.Sha] : [MergeScenario.Tip]);

    public AutomaticMerge Merge(string first, string second) => new(MergeScenario.Tree, [], null);
}
