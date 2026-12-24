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

    public string? File(string commit, string path) => null;

    public IReadOnlyList<string> Files(string commit) => [];

    public IReadOnlyList<string> MergeBases(string first, string second) => [];

    public IReadOnlyList<string> ChangedPaths(string from, string to) => [];

    public AutomaticMerge Merge(string first, string second) => new(MergeScenario.Tree, [], null);

    public (IReadOnlyList<FileChange> Changes, string? File) Merged(string first, string second, string path) => ([], null);

    public IReadOnlyList<LoggedCommit> History(params string[] tips) =>
        [.. tips.Append(MergeScenario.ReviewBase).Distinct().Select(sha => new LoggedCommit(sha, sha == MergeScenario.ReviewBase ? [] : [MergeScenario.ReviewBase], MergeScenario.Tree, "work"))];

    public IReadOnlyDictionary<string, IReadOnlyList<FileChange>> Changes(params string[] tips) => new Dictionary<string, IReadOnlyList<FileChange>>();

    public IReadOnlyList<string?> Undone(LoggedCommit commit, IReadOnlyList<string> on) => [.. on.Select(_ => (string?)null)];
}
