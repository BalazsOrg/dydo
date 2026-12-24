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

    // The commits between the two that hold the head, met with the first-parent line.
    public LoggedCommit? EntryOf(string tip, string head)
    {
        var what = $"tell how {CommitSha.Short(head)} came into {CommitSha.Short(tip)}";
        var holding = Lines(Ask(what, "rev-list", "--ancestry-path", tip, "^" + head)).ToHashSet();
        var line = Lines(Ask(what, "rev-list", "--first-parent", tip, "^" + head));
        if (line.LastOrDefault(holding.Contains) is not { } entry)
            return null;
        var commit = Log(what, "-1", entry)[0];
        return commit.Parents[0] == head ? null : commit;
    }

    public (string Tree, IReadOnlyList<string> Parents) Read(string commit) =>
        Lines(Ask($"read {CommitSha.Short(commit)}", "rev-parse", commit + "^{tree}", commit + "^@")) is [var tree, .. var parents]
            ? (tree, parents)
            : throw MergeStop.ToolError($"git named no tree for {CommitSha.Short(commit)}; nothing merged");

    public string? File(string commit, string path)
    {
        var what = $"read {path} at {CommitSha.Short(commit)}";
        return Ask(what, "ls-tree", "--name-only", commit, "--", path).Length == 0 ? null : Ask(what, "cat-file", "blob", $"{commit}:{path}");
    }

    public IReadOnlyList<string> Files(string commit) =>
        Ask($"list the files of {CommitSha.Short(commit)}", "ls-tree", "-r", "-z", "--full-tree", "--name-only", commit).Split('\0', StringSplitOptions.RemoveEmptyEntries);

    public IReadOnlyList<string> MergeBases(string first, string second) =>
        Lines(Ask($"tell what {CommitSha.Short(first)} and {CommitSha.Short(second)} share", "merge-base", "--all", first, second));

    public IReadOnlyList<string> ChangedPaths(string from, string to) =>
        Ask($"tell what {CommitSha.Short(to)} changes", "diff-tree", "-r", "-z", "--no-renames", "--ignore-submodules=none", "--name-only", from, to)
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);

    public AutomaticMerge Merge(string first, string second)
    {
        var merge = AutomaticMerge.Of(root, first, second);
        return merge.Error == null
            ? merge
            : throw MergeStop.ToolError($"git could not merge {CommitSha.Short(first)} and {CommitSha.Short(second)}; nothing merged: {merge.Error}");
    }

    public MergedChange Merged(string target, string head)
    {
        var (changes, profile, error) = AutomaticMerge.Contents(root, target, head, DytestCoverage.ProfileName);
        if (error != null)
            throw MergeStop.ToolError($"git could not show what the merge of {CommitSha.Short(target)} and {CommitSha.Short(head)} changes; nothing merged: {error}");
        var moves = changes.Where(change => change.Length == 3).Select(change => (From: change[1], To: change[2])).ToList();
        return new MergedChange(
            [.. changes.Where(change => change.Length == 2).Select(change => new FileChange(change[0], change[1])),
                .. moves.SelectMany(move => new[] { new FileChange("D", move.From), new FileChange("A", move.To) })],
            moves, profile);
    }

    public IReadOnlyList<LoggedCommit> History(params string[] tips) => Log("read the history of the merge", ["--topo-order", .. tips]);

    // A commit's record starts with \x01 and its SHA; a status and a path follow for each file, every entry ended by NUL.
    public IReadOnlyDictionary<string, IReadOnlyList<FileChange>> Changes(params string[] tips)
    {
        var changes = new Dictionary<string, IReadOnlyList<FileChange>>();
        var files = new List<FileChange>();
        using var entries = Ask("read what each commit changed", ["log", "-z", "--no-show-signature", "--no-merges", "--no-renames", "--name-status", "--format=%x01%H", .. tips])
            .Split('\0').AsEnumerable().GetEnumerator();
        while (entries.MoveNext())
        {
            var entry = entries.Current.Trim('\n');
            if (entry.StartsWith('\x01'))
                changes[entry[1..]] = files = [];
            else if (entry.Length > 0 && entries.MoveNext())
                files.Add(new FileChange(entry, entries.Current));
        }
        return changes;
    }

    public IReadOnlyList<string?> Undone(LoggedCommit commit, IReadOnlyList<string> on)
    {
        var (trees, error) = AutomaticMerge.Undone(root, commit.Sha, commit.Parents[0], on);
        return error == null ? trees : throw MergeStop.ToolError($"git could not tell what undid {CommitSha.Short(commit.Sha)}; nothing merged: {error}");
    }

    // NUL ends a record, and a message cannot hold one.
    private List<LoggedCommit> Log(string what, params string[] range) =>
    [
        .. Ask(what, ["log", "-z", "--no-show-signature", "--format=%H%n%P%n%T%n%B", .. range]).Replace("\r\n", "\n")
            .Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(record => record.Split('\n', 4))
            .Select(record => new LoggedCommit(record[0], record[1].Split(' ', StringSplitOptions.RemoveEmptyEntries), record[2], record[3]))
    ];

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
