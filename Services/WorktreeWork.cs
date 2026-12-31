namespace DynaDocs.Services;

using DynaDocs.Utils;

internal sealed record WorktreeWork(WorktreeEntry Tree, string Directory, UncommittedSnapshot Snapshot, ArchivePlan Plan, IReadOnlyList<string> Commits, IReadOnlyList<string> Nested) : IDisposable
{
    public bool IsEmpty => Plan.IsEmpty && Commits.Count == 0;

    public static WorktreeWork Read(WorktreeEntry tree, IReadOnlyList<string> evidenceRoots, string gitCommonDirectory, CommitHolders holders, bool branchGoes)
    {
        var folder = System.IO.Directory.Exists(tree.Path);
        var directory = folder ? tree.Path : Record(tree, gitCommonDirectory);
        if (tree.Branch == null
                ? SafeDeleteGit.Require(directory, "rev-parse", "--verify", "HEAD") != tree.Head
                : SafeDeleteGit.Read(directory, "symbolic-ref", "-q", "HEAD").Text.Trim() != "refs/heads/" + tree.Branch)
            throw new InvalidDataException("its HEAD moved while it was being read; run this again");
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

    private static string Record(WorktreeEntry tree, string gitCommonDirectory) =>
        LinkedWorktree.Registered(gitCommonDirectory).FirstOrDefault(other => PathContainment.Same(other.Folder, PathContainment.Real(tree.Path))).Record
            ?? throw new InvalidDataException("git's own record of it cannot be found, so what it holds is unknown");

    public bool Matches(WorktreeWork before, string? entry)
    {
        if (Directory != before.Directory || !Nested.SequenceEqual(before.Nested) || !Commits.SequenceEqual(before.Commits) || !Snapshot.SameTrees(before.Snapshot) || !Plan.Matches(before.Plan))
            return false;
        return entry == null || UncommittedArchive.Read(entry).Files!.Where(file => file.Sha256 != null)
            .All(file => SafeDeletePaths.Hash(LinkSafeDelete.Extended(Path.Combine(Tree.Path, file.Path))) == file.Sha256);
    }

    public void Dispose() => Snapshot.Dispose();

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

    // QUIRK(Git): branch -d drops the branch's settings with it.
    private static string[] Description(string directory, string branch) =>
        SafeDeleteGit.Read(directory, "config", "--get", $"branch.{branch}.description") is { Ok: true } text ? [$"the description of branch {branch}: {text.Text.Trim()}"] : [];

    private static string CommitOf(string directory, (string Name, string Object) owned)
    {
        var type = SafeDeleteGit.Require(directory, "cat-file", "-t", owned.Object);
        return type == "commit" ? owned.Object
            : throw new InvalidDataException($"its private ref {owned.Name} names a {type}, which an entry cannot hold; name it by a tag, or delete that ref, first");
    }
}
