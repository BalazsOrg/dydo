namespace DynaDocs.Services;

/// <summary>
/// What removing a worktree would lose now: its files (<see cref="Plan"/>), its tracked work as trees
/// (<see cref="Snapshot"/>) and the commits nothing else holds (<see cref="Commits"/>). A tree whose folder is gone
/// has no files; only a detached HEAD is left to lose.
/// </summary>
internal sealed record WorktreeWork(WorktreeEntry Tree, UncommittedSnapshot? Snapshot, ArchivePlan Plan, IReadOnlyList<string> Commits) : IDisposable
{
    public bool IsEmpty => Plan.IsEmpty && Commits.Count == 0;

    /// <summary>
    /// Reads the tree. <paramref name="originIsFresh"/> says this run fetched origin, or is a dry run: only then does a
    /// remote-tracking ref hold a commit, since a stale one goes with the next prune.
    /// </summary>
    public static WorktreeWork Read(WorktreeEntry tree, IReadOnlyList<string> evidenceRoots, string repository, bool originIsFresh)
    {
        string[] holders = originIsFresh ? ["--branches", "--tags", "--remotes=origin"] : ["--branches", "--tags"];
        if (!Directory.Exists(tree.Path))
        {
            var head = tree.Branch == null ? Unheld(repository, [tree.Head!], holders) : [];
            return new WorktreeWork(tree, head.Count == 0 ? null : UncommittedSnapshot.Same(repository, tree.Head!), new ArchivePlan([], [], [], [], [], [], 0), head);
        }

        // A commit made on the branch meanwhile is safe there; one on a detached HEAD, or on another branch, would go unseen.
        if (tree.Branch == null
                ? SafeDeleteGit.Require(tree.Path, "rev-parse", "--verify", "HEAD") != tree.Head
                : SafeDeleteGit.Read(tree.Path, "symbolic-ref", "-q", "HEAD").Text.Trim() != "refs/heads/" + tree.Branch)
            throw new InvalidDataException("its HEAD moved while it was being read; run this again");
        var snapshot = UncommittedSnapshot.Take(tree.Path, tree.Head!);
        try
        {
            return new WorktreeWork(tree, snapshot, ArchivePlan.Collect(tree.Path, snapshot.Tracked, evidenceRoots),
                Unheld(tree.Path, [.. tree.Branch == null ? new[] { tree.Head! } : [], .. Private(tree)], holders));
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    /// <summary>Whether the tree still holds exactly what <paramref name="before"/> read and <paramref name="entry"/> archived.</summary>
    public bool Matches(WorktreeWork before, string? entry)
    {
        if (!Commits.SequenceEqual(before.Commits) || (Snapshot == null) != (before.Snapshot == null))
            return false;
        if (Snapshot != null && !Snapshot.SameTrees(before.Snapshot!) || !Plan.Matches(before.Plan))
            return false;
        // The copied files are compared with what the entry recorded.
        return entry == null || UncommittedArchive.Read(entry).Files!.Where(file => file.Sha256 != null)
            .All(file => SafeDeletePaths.Hash(LinkSafeDelete.Extended(Path.Combine(Tree.Path, file.Path))) == file.Sha256);
    }

    public void Dispose() => Snapshot?.Dispose();

    // The commits only this worktree's own folder names: its HEAD's log and its private refs. What the branch's own
    // log names too, such as an amended commit, belongs to the branch.
    private static IEnumerable<string> Private(WorktreeEntry tree)
    {
        var named = Lines(tree.Path, "reflog", "show", "--format=%H", "HEAD")
            .Concat(Lines(tree.Path, "for-each-ref", "--format=%(objectname)", "refs/worktree", "refs/bisect", "refs/rewritten"));
        return tree.Branch == null ? named : named.Except(Lines(tree.Path, "reflog", "show", "--format=%H", "refs/heads/" + tree.Branch));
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
