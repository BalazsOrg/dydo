namespace DynaDocs.Services.Merge;

/// <summary>
/// The commit graph as git reads it in the project's checkout. A missing commit is fetched by its SHA, which
/// moves no branch, tag or <c>FETCH_HEAD</c>. Local replace refs are ignored, since GitHub merges the commits
/// as they are, and a shallow checkout is refused, since its cut history can hide the merge base.
/// </summary>
internal sealed class GitCommitGraph(string root) : ICommitGraph
{
    private static readonly Dictionary<string, string> NoReplacements = new() { ["GIT_NO_REPLACE_OBJECTS"] = "1" };

    public void Require(params string[] commits)
    {
        if (Ask("tell whether the checkout is shallow", "rev-parse", "--is-shallow-repository").Trim() != "false")
            throw MergeStop.Refused($"{root} is a shallow checkout, which cannot show what the merge gives; run git fetch --unshallow and rerun");
        var missing = commits.Where(commit => !Git("cat-file", "-e", commit + "^{commit}").Ok).ToArray();
        if (missing.Length == 0)
            return;
        var fetch = Git(["fetch", "--quiet", "--no-tags", "--no-write-fetch-head", "--no-recurse-submodules", "--no-auto-maintenance", "origin", .. missing]);
        if (!fetch.Ok)
            throw MergeStop.ToolError($"could not fetch {string.Join(" and ", missing.Select(CommitSha.Short))} from origin; nothing merged: {fetch.Error}");
    }

    public bool Contains(string tip, string commit)
    {
        var answer = Git("merge-base", "--is-ancestor", commit, tip);
        return answer.ExitCode is 0 or 1
            ? answer.Ok
            : throw Unanswered($"tell whether {CommitSha.Short(tip)} contains {CommitSha.Short(commit)}", answer);
    }

    // The commits between the two that hold the head, met with the first-parent line. NUL ends a record and a message cannot hold one.
    public TargetCommit? EntryOf(string tip, string head)
    {
        var what = $"tell how {CommitSha.Short(head)} came into {CommitSha.Short(tip)}";
        var holding = Lines(Ask(what, "rev-list", "--ancestry-path", tip, "^" + head)).ToHashSet();
        var line = Lines(Ask(what, "rev-list", "--first-parent", tip, "^" + head));
        if (line.LastOrDefault(holding.Contains) is not { } entry)
            return null;
        var record = Ask(what, "log", "-1", "--no-show-signature", "--format=%P%n%B", entry).Replace("\r\n", "\n").Split('\n', 2);
        var parents = record[0].Split(' ');
        return parents[0] == head ? null : new TargetCommit(entry, parents, record[1]);
    }

    public (string Tree, IReadOnlyList<string> Parents) Read(string commit) =>
        Lines(Ask($"read {CommitSha.Short(commit)}", "rev-parse", commit + "^{tree}", commit + "^@")) is [var tree, .. var parents]
            ? (tree, parents)
            : throw MergeStop.ToolError($"git named no tree for {CommitSha.Short(commit)}; nothing merged");

    public AutomaticMerge Merge(string first, string second)
    {
        var merge = AutomaticMerge.Of(root, first, second);
        return merge.Error == null
            ? merge
            : throw MergeStop.ToolError($"git could not merge {CommitSha.Short(first)} and {CommitSha.Short(second)}; nothing merged: {merge.Error}");
    }

    private string Ask(string what, params string[] arguments)
    {
        var answer = Git(arguments);
        return answer.Ok ? answer.Text : throw Unanswered(what, answer);
    }

    private static MergeStop Unanswered(string what, GitResult answer) =>
        MergeStop.ToolError($"git could not {what}; nothing merged: {answer.Error}");

    private GitResult Git(params string[] arguments) => GitRunner.RunIsolated(root, NoReplacements, arguments);

    private static string[] Lines(string text) => text.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
