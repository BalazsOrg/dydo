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

    public IReadOnlyList<string> MergesSince(string tip, string head) => [];

    public (string Tree, IReadOnlyList<string> Parents) Read(string commit) => (MergeScenario.Tree, [MergeScenario.Tip]);

    public AutomaticMerge Merge(string first, string second) => new(MergeScenario.Tree, [], null);
}
