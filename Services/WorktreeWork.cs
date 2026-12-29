namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// What removing a worktree would lose now: its files (<see cref="Plan"/>), its tracked work as trees
/// (<see cref="Snapshot"/>) and the commits nothing else holds (<see cref="Commits"/>). A tree whose folder is gone
/// has no files, but git's record of it (<see cref="Directory"/>) still names commits and can hold staged work.
/// <see cref="Nested"/> is the state of the repositories inside, which are not archived but have to be the ones that were judged.
/// </summary>
internal sealed record WorktreeWork(WorktreeEntry Tree, string Directory, UncommittedSnapshot Snapshot, ArchivePlan Plan, IReadOnlyList<string> Commits, IReadOnlyList<string> Nested) : IDisposable
{
    public bool IsEmpty => Plan.IsEmpty && Commits.Count == 0;

    /// <summary>
    /// Reads the tree. A branch this run will delete (<paramref name="branchGoes"/>) is read as the tree's, with its log;
    /// <paramref name="holders"/> then no longer counts it.
    /// </summary>
    public static WorktreeWork Read(WorktreeEntry tree, IReadOnlyList<string> evidenceRoots, string gitCommonDirectory, CommitHolders holders, bool branchGoes)
    {
        var folder = System.IO.Directory.Exists(tree.Path);
        var directory = folder ? tree.Path : Record(tree, gitCommonDirectory);
        // A commit made on the branch meanwhile is safe there; one on a detached HEAD, or on another branch, would go unseen.
        if (tree.Branch == null
                ? SafeDeleteGit.Require(directory, "rev-parse", "--verify", "HEAD") != tree.Head
                : SafeDeleteGit.Read(directory, "symbolic-ref", "-q", "HEAD").Text.Trim() != "refs/heads/" + tree.Branch)
            throw new InvalidDataException("its HEAD moved while it was being read; run this again");
        // First, so that the worktree's own contents are read last.
        var (onlyLogged, nested) = NestedRepositories.Read(folder ? tree.Path : null, SafeDeleteGit.Require(directory, "rev-parse", "--absolute-git-dir"));
        var snapshot = folder ? UncommittedSnapshot.Take(directory, tree.Head!) : UncommittedSnapshot.Staged(directory, tree.Head!);
        try
        {
            var plan = folder ? ArchivePlan.Collect(directory, snapshot.Tracked, evidenceRoots) : new ArchivePlan(snapshot.Tracked, [], [], [], [], [], 0, []);
            plan = plan with { LeftOut = [.. plan.LeftOut, .. onlyLogged, .. branchGoes ? Description(directory, tree.Branch!) : []] };
            return new WorktreeWork(tree, directory, snapshot, plan, holders.Unheld(Own(tree, directory, branchGoes)), nested);
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    /// <summary>The folder git keeps for a linked worktree, found without the worktree's own folder.</summary>
    private static string Record(WorktreeEntry tree, string gitCommonDirectory) =>
        LinkedWorktree.Registered(gitCommonDirectory).FirstOrDefault(other => PathContainment.Same(other.Folder, PathContainment.Real(tree.Path))).Record
            ?? throw new InvalidDataException("git's own record of it cannot be found, so what it holds is unknown");

    /// <summary>Whether the tree still holds exactly what <paramref name="before"/> read and <paramref name="entry"/> archived.</summary>
    public bool Matches(WorktreeWork before, string? entry)
    {
        if (Directory != before.Directory || !Nested.SequenceEqual(before.Nested) || !Commits.SequenceEqual(before.Commits) || !Snapshot.SameTrees(before.Snapshot) || !Plan.Matches(before.Plan))
            return false;
        // The copied files are compared with what the entry recorded.
        return entry == null || UncommittedArchive.Read(entry).Files!.Where(file => file.Sha256 != null)
            .All(file => SafeDeletePaths.Hash(LinkSafeDelete.Extended(Path.Combine(Tree.Path, file.Path))) == file.Sha256);
    }

    public void Dispose() => Snapshot.Dispose();

    // The commits git's record of this worktree names: its HEAD, its private refs and their logs. What the branch's
    // own log names too, such as an amended commit, belongs to the branch while the branch stays.
    private static IEnumerable<string> Own(WorktreeEntry tree, string directory, bool branchGoes)
    {
        var named = RefLog.Commits(directory, "HEAD").Append(SafeDeleteGit.Require(directory, "rev-parse", "--verify", "HEAD")).Append(tree.Head!)
            .Concat(RefLog.OwnedBy(directory).SelectMany(owned => RefLog.Commits(directory, owned.Name).Append(CommitOf(directory, owned))))
            .Concat(RefLog.BeforeLastMove(directory));
        if (tree.Branch == null)
            return named;
        var branch = RefLog.Commits(directory, "refs/heads/" + tree.Branch);
        return branchGoes ? named.Concat(branch) : named.Except(branch);
    }

    // git branch -d drops a branch's settings with it, and this one is text somebody wrote.
    private static string[] Description(string directory, string branch) =>
        SafeDeleteGit.Read(directory, "config", "--get", $"branch.{branch}.description") is { Ok: true } text ? [$"the description of branch {branch}: {text.Text.Trim()}"] : [];

    private static string CommitOf(string directory, (string Name, string Object) owned)
    {
        var type = SafeDeleteGit.Require(directory, "cat-file", "-t", owned.Object);
        return type == "commit" ? owned.Object
            : throw new InvalidDataException($"its private ref {owned.Name} names a {type}, which an entry cannot hold; name it by a tag, or delete that ref, first");
    }
}
