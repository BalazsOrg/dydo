namespace DynaDocs.Services.Merge;

/// <summary>What git knows of work that landed on the target and of the commits that undid it.</summary>
internal sealed partial class GitCommitGraph
{
    public IReadOnlyList<string> Landings(string tip, string branch, string head)
    {
        var what = $"tell how the commits {CommitSha.Short(head)} builds on came into {CommitSha.Short(tip)}";
        var builtOn = Lines(Ask(what, "rev-list", "--boundary", head, "^" + tip)).Where(line => line[0] == '-').Select(line => line[1..]);
        var named = Log(what, "--first-parent", "--merges", tip).FirstOrDefault(merge => IsMergeOf(merge.Subject, branch));
        return [.. builtOn.Select(commit => EntryOf(tip, commit)?.Sha)
            .Append(named != null && Contains(head, named.Parents[1]) ? named.Sha : null).OfType<string>().Distinct()];
    }

    // The subject dydo merge and GitHub give a merge. An owner holds no slash, a branch may.
    private static bool IsMergeOf(string subject, string branch) =>
        subject.StartsWith("Merge pull request #", StringComparison.Ordinal) && subject.Split('/', 2) is [_, var name] && name == branch;

    public IReadOnlyList<LoggedCommit> Brought(string merge) =>
        Log($"read what {CommitSha.Short(merge)} brought in", "--no-merges", merge, $"^{merge}^1");

    public IReadOnlyList<LoggedCommit> Since(string commit, params string[] tips) =>
        Log($"read what followed {CommitSha.Short(commit)}", ["--no-merges", "--topo-order", "--ancestry-path", .. tips, "^" + commit]);

    // A commit that changes nothing undoes nothing, though what was undone already stays undone on it.
    public IReadOnlyList<LoggedCommit> Undoing(string commit, IReadOnlyList<LoggedCommit> later)
    {
        if (later.Count == 0 || Read(commit).Parents is not [var before, ..])
            return [];
        var undone = AutomaticMerge.Undone(root, commit, before, [.. later.Select(one => one.Parents[0])]);
        return undone.Error == null
            ? [.. later.Zip(undone.Trees).Where(pair => pair.First.Tree == pair.Second && Read(pair.First.Parents[0]).Tree != pair.First.Tree).Select(pair => pair.First)]
            : throw MergeStop.ToolError($"git could not tell what undid {CommitSha.Short(commit)}; nothing merged: {undone.Error}");
    }

    // NUL ends a record, and a message cannot hold one.
    private List<LoggedCommit> Log(string what, params string[] range) =>
    [
        .. Ask(what, ["log", "-z", "--no-show-signature", "--format=%H%n%P%n%T%n%B", .. range]).Replace("\r\n", "\n")
            .Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(record => record.Split('\n', 4))
            .Select(record => new LoggedCommit(record[0], record[1].Split(' '), record[2], record[3]))
    ];
}
