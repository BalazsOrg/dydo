namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// What removing a worktree would lose now: its files (<see cref="Plan"/>), its tracked work as trees
/// (<see cref="Snapshot"/>) and the commits nothing else holds (<see cref="Commits"/>). A tree whose folder is gone
/// has no files, but git's record of it (<see cref="Directory"/>) still names commits and can hold staged work.
/// </summary>
internal sealed record WorktreeWork(WorktreeEntry Tree, string Directory, UncommittedSnapshot Snapshot, ArchivePlan Plan, IReadOnlyList<string> Commits) : IDisposable
{
    public bool IsEmpty => Plan.IsEmpty && Commits.Count == 0;

    /// <summary>
    /// Reads the tree. <paramref name="originIsFresh"/> says this run fetched origin, or is a dry run: only then does a
    /// remote-tracking ref hold a commit, since a stale one goes with the next prune. A branch this run will delete
    /// (<paramref name="branchGoes"/>) takes its log with it, so what only that log names is read as the tree's.
    /// </summary>
    public static WorktreeWork Read(WorktreeEntry tree, IReadOnlyList<string> evidenceRoots, string gitCommonDirectory, bool originIsFresh, bool branchGoes)
    {
        var folder = System.IO.Directory.Exists(tree.Path);
        var directory = folder ? tree.Path : Record(tree, gitCommonDirectory);
        // A commit made on the branch meanwhile is safe there; one on a detached HEAD, or on another branch, would go unseen.
        if (tree.Branch == null
                ? SafeDeleteGit.Require(directory, "rev-parse", "--verify", "HEAD") != tree.Head
                : SafeDeleteGit.Read(directory, "symbolic-ref", "-q", "HEAD").Text.Trim() != "refs/heads/" + tree.Branch)
            throw new InvalidDataException("its HEAD moved while it was being read; run this again");
        var snapshot = folder ? UncommittedSnapshot.Take(directory, tree.Head!) : UncommittedSnapshot.Staged(directory, tree.Head!);
        try
        {
            var plan = folder ? ArchivePlan.Collect(directory, snapshot.Tracked, evidenceRoots) : new ArchivePlan(snapshot.Tracked, [], [], [], [], [], 0);
            string[] holders = originIsFresh ? ["--branches", "--tags", "--remotes=origin"] : ["--branches", "--tags"];
            return new WorktreeWork(tree, directory, snapshot, plan, Unheld(directory, Own(tree, directory, branchGoes), holders));
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    /// <summary>The folder git keeps for a linked worktree, found without the worktree's own folder.</summary>
    public static string Record(WorktreeEntry tree, string gitCommonDirectory)
    {
        var records = Path.Combine(gitCommonDirectory, "worktrees");
        return (System.IO.Directory.Exists(records) ? System.IO.Directory.EnumerateDirectories(records) : []).FirstOrDefault(record =>
        {
            var pointer = Path.Combine(record, "gitdir");
            return File.Exists(pointer)
                && PathContainment.Same(Path.GetFullPath(File.ReadAllText(pointer).Trim(), record), Path.Combine(tree.Path, ".git"));
        }) ?? throw new InvalidDataException("git's own record of it cannot be found, so what it holds is unknown");
    }

    /// <summary>Whether the tree still holds exactly what <paramref name="before"/> read and <paramref name="entry"/> archived.</summary>
    public bool Matches(WorktreeWork before, string? entry)
    {
        if (Directory != before.Directory || !Commits.SequenceEqual(before.Commits) || !Snapshot.SameTrees(before.Snapshot) || !Plan.Matches(before.Plan))
            return false;
        // The copied files are compared with what the entry recorded.
        return entry == null || UncommittedArchive.Read(entry).Files!.Where(file => file.Sha256 != null)
            .All(file => SafeDeletePaths.Hash(LinkSafeDelete.Extended(Path.Combine(Tree.Path, file.Path))) == file.Sha256);
    }

    public void Dispose() => Snapshot.Dispose();

    // The commits git's record of this worktree names: a detached HEAD, its HEAD's log and its private refs. What the
    // branch's own log names too, such as an amended commit, belongs to the branch while the branch stays.
    private static IEnumerable<string> Own(WorktreeEntry tree, string directory, bool branchGoes)
    {
        var named = Lines(directory, "reflog", "show", "--format=%H", "HEAD")
            .Concat(Lines(directory, "for-each-ref", "--format=%(objectname)", "refs/worktree", "refs/bisect", "refs/rewritten"));
        if (tree.Branch == null)
            return named.Prepend(tree.Head!);
        var branch = Lines(directory, "reflog", "show", "--format=%H", "refs/heads/" + tree.Branch);
        return branchGoes ? named.Concat(branch) : named.Except(branch);
    }

    private static List<string> Unheld(string directory, IEnumerable<string> commits, string[] holders)
    {
        var asked = commits.Distinct().ToList();
        if (asked.Count == 0)
            return [];
        var unheld = Lines(directory, ["rev-list", "--ignore-missing", .. asked, "--not", .. holders]).ToHashSet();
        return [.. asked.Where(unheld.Contains)];
    }

    private static string[] Lines(string directory, params string[] args) =>
        SafeDeleteGit.Require(directory, args).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
