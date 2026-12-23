namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo archive clean</c>: removes linked worktrees of the repository around <paramref name="currentDirectory"/>
/// without losing work. Uncommitted work, and a detached HEAD no branch, tag or remote ref holds, is archived first
/// (<see cref="UncommittedArchive"/>) and read again just before the removal; links inside a
/// tree are unlinked before anything recursive runs (<see cref="LinkSafeDelete"/>), and a local branch
/// is deleted only when <see cref="MergedBranchJudge"/> finds its tip merged into origin's default branch. The main
/// checkout, the tree holding the current directory, locked trees, trees in the middle of a Git operation, trees whose
/// submodules hold work (<see cref="SubmoduleWork"/>), trees whose dydo.json cannot be parsed, trees in use and T3's
/// trees are skipped with the reason.
/// Prints one line per worktree, ending with what happened to its branch. A dry run changes nothing, so it runs no
/// busy check (the Windows probe moves the folder) and says so.
/// </summary>
internal sealed class WorktreeCleaner(string currentDirectory, SafeDeleteDependencies dependencies, TextWriter output, TextWriter warnings)
{
    public int Clean(IReadOnlyList<string> targets, bool all, bool dryRun)
    {
        if (all == targets.Count > 0)
            return Error("name the worktree to clean, by path or branch, and run from outside it: "
                + "dydo archive clean --dry-run <worktree>, then dydo archive clean <worktree>. A named worktree and --all do not combine.");
        try
        {
            var repository = new SafeDeleteRepository(currentDirectory);
            var archive = ArchiveCleanup.Open(repository, currentDirectory, dependencies);
            var store = new SafeDeleteStore(repository.Root, output);
            using var held = dryRun ? null : Hold(store);
            return Clean(new Run(repository, archive, store, new MergedBranchJudge(currentDirectory, dryRun), all, dryRun, dependencies.Now().UtcDateTime),
                targets);
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return Error(ex.Message);
        }
    }

    private int Clean(Run run, IReadOnlyList<string> targets)
    {
        var problem = false;
        foreach (var (target, tree) in Select(run.Repository.Trees, targets, run.All))
        {
            var outcome = tree == null
                ? new Outcome($"skipped {target}: not a worktree of this repository", Removed: false, Failed: false)
                : CleanOne(tree, run);
            output.WriteLine(outcome.Line);
            // A named worktree that was not removed is a refusal; --all skips are expected.
            problem |= outcome.Failed || (!run.All && !outcome.Removed);
        }

        problem |= !ArchiveCleanup.Run(run.Store, run.Archive, run.Now, run.Written, run.DryRun, output);
        return problem ? ExitCodes.ToolError : ExitCodes.Success;
    }

    // Behind a link the archive is never used, so there is nothing to lock: a tree with work then fails
    // on its own line, and a tree without any still goes.
    private static FileStream? Hold(SafeDeleteStore store)
    {
        try
        {
            return store.Lock();
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private Outcome CleanOne(WorktreeEntry tree, Run run)
    {
        try
        {
            var skip = SkipReason(tree, run, out var evidenceRoots);
            return skip == null ? Remove(tree, run, evidenceRoots)
                : new Outcome($"skipped {WorktreeEntry.OneLine(tree.Path)}: {WorktreeEntry.OneLine(skip)}{Kept(tree)}", Removed: false, Failed: false);
        }
        catch (ProbeStrandedException ex)
        {
            return Stranded(tree, ex);
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return Failure(tree, ex.Message);
        }
    }

    // The lock keeps git worktree prune from dropping the tree's admin entry while its folder sits at the probe path.
    private Outcome Stranded(WorktreeEntry tree, ProbeStrandedException ex)
    {
        var locked = GitRunner.Run(currentDirectory, "worktree", "lock", "--reason",
            $"dydo archive clean's busy check left it at {ex.Probe}", tree.Path).Ok;
        var moveBack = $"Move-Item -LiteralPath '{ex.Probe}' -Destination '{tree.Path}'";
        return Failure(tree, locked
            ? $"{ex.Message}; it is locked so git worktree prune keeps it. Move it back with {moveBack}, then git worktree unlock '{tree.Path}'"
            : $"{ex.Message}; run no git worktree prune until it is back. Move it back with {moveBack}");
    }

    // A dydo.json that cannot be parsed leaves the evidence folders unknown, so the tree stays.
    private string? SkipReason(WorktreeEntry tree, Run run, out IReadOnlyList<string> evidenceRoots)
    {
        evidenceRoots = [];
        if (tree.IsMain)
            return "the main checkout is never removed";
        if (PathContainment.Within(currentDirectory, tree.Path))
            return "the current directory is inside it";
        if (dependencies.T3.Refusal(tree.Path) is { } t3)
            return t3;
        if (tree.Locked)
            return "it is locked";
        if (!Directory.Exists(tree.Path))
            return run.All ? "its folder is missing, perhaps on a drive that is not mounted; name it to drop its registration" : null;
        if (SafeDeleteRepository.InProgress(SafeDeleteGit.Require(tree.Path, "rev-parse", "--absolute-git-dir")) is { } operation)
            return $"a Git operation is under way there ({operation}); finish or abort it first";
        if (SafeDeleteGit.Require(tree.Path, "ls-files", "--unmerged").Length > 0)
            return "it has unresolved conflicts; resolve or discard them first";
        var roots = ArchivePlan.EvidenceRoots(tree.Path, tree.Head, out var unknown);
        if (roots == null)
            return unknown;
        evidenceRoots = roots;
        return SubmoduleWork.Find(tree.Path) ?? (run.DryRun ? null : dependencies.FindUse(tree.Path));
    }

    private Outcome Remove(WorktreeEntry tree, Run run, IReadOnlyList<string> evidenceRoots)
    {
        var verdict = tree.Branch == null ? (Delete: false, Reason: "detached HEAD") : run.Judge.Judge(tree.Head!);
        using var work = Work.Read(tree, evidenceRoots, currentDirectory);
        var plan = work.Plan;
        var entry = work.IsEmpty ? null : run.Archive.NewEntryPath(tree.Label, run.Now);
        Warn(tree, work, entry, run.DryRun);

        if (run.DryRun)
            return new Outcome(Describe(tree, entry, "would remove", "would archive and remove") + BuildOutputNote(plan)
                + BranchNote(tree, verdict, verdict.Delete ? "would be deleted" : "would be kept") + "; busy check not run in a dry run",
                Removed: true, Failed: false);

        if (entry != null)
        {
            try
            {
                run.Archive.Write(entry, plan, work.Snapshot!, tree, run.Now);
            }
            catch (Exception ex) when (ArchiveFailure.Expected(ex))
            {
                return Failure(tree, $"archiving its work failed, so nothing was removed: {ex.Message}");
            }

            run.Written.Add(entry);
        }

        dependencies.Checkpoint("before-clean-delete");
        var archived = entry == null ? "" : $"; its work so far is archived in {entry}";
        using (var now = Work.Read(tree, evidenceRoots, currentDirectory))
            if (!now.Matches(work, entry))
                return Failure(tree, "it changed while it was being archived, so nothing was removed; run this again" + archived);
        if (!DeleteWorktree(tree.Path))
            return Failure(tree, "the folder could not be deleted" + (entry == null ? "" : $"; its work is archived in {entry}"));
        var deleted = verdict.Delete && DeleteMergedBranch(currentDirectory, tree.Branch!, tree.Head!);
        return new Outcome(Describe(tree, entry, "removed", "archived and removed") + BuildOutputNote(plan)
            + BranchNote(tree, verdict, deleted ? "deleted" : "kept"), Removed: true, Failed: false);
    }

    private static Outcome Failure(WorktreeEntry tree, string reason) =>
        new($"failed {WorktreeEntry.OneLine(tree.Path)}: {WorktreeEntry.OneLine(reason)}{Kept(tree)}", Removed: false, Failed: true);

    // A tree that stays keeps its branch too.
    private static string Kept(WorktreeEntry tree) => BranchNote(tree, (false, "worktree not removed"), "kept");

    // git worktree remove drops only this tree's registration, also once its folder is gone;
    // git worktree prune would drop every tree whose folder is away, such as one on an unmounted drive.
    private bool DeleteWorktree(string path)
    {
        if (Directory.Exists(path))
            LinkSafeDelete.UnlinkAll(path);
        GitRunner.Run(currentDirectory, "worktree", "remove", "--force", path);
        if (!Directory.Exists(path))
            return true;
        LinkSafeDelete.DeleteTree(path);
        GitRunner.Run(currentDirectory, "worktree", "remove", "--force", path);
        return !Directory.Exists(path);
    }

    // git branch -d also demands the branch be merged into HEAD (or its upstream), which a stale
    // main checkout fails. The judge proved verifiedTip merged into origin's default branch, so the fallback
    // deletes the ref only while it still points there: a ref that moved since the verdict is kept.
    internal static bool DeleteMergedBranch(string repository, string branch, string verifiedTip) =>
        GitRunner.Run(repository, "branch", "-d", branch).Ok
        || GitRunner.Run(repository, "update-ref", "-d", $"refs/heads/{branch}", verifiedTip).Ok;

    private static string Describe(WorktreeEntry tree, string? entry, string plain, string archived) =>
        entry == null ? $"{plain} {tree.Path}" : $"{archived} {tree.Path} -> {entry}";

    private static string BuildOutputNote(ArchivePlan plan) =>
        plan.SkippedBuildOutput == 0 ? "" : $"; {BuildOutputSkipped(plan)}";

    private static string BuildOutputSkipped(ArchivePlan plan) =>
        $"{plan.SkippedBuildOutput} build-output file(s) under agents/ not archived (bin, obj, node_modules, .vs)";

    private static string BranchNote(WorktreeEntry tree, (bool Delete, string Reason) verdict, string outcome) =>
        tree.Branch == null ? "; no branch (detached HEAD)" : $"; branch {tree.Branch} {outcome} ({verdict.Reason})";

    private void Warn(WorktreeEntry tree, Work work, string? entry, bool dryRun)
    {
        if (entry == null)
            return;
        var plan = work.Plan;
        warnings.WriteLine($"WARNING: {tree.Path} holds uncommitted work; dydo archive clean {(dryRun ? "would archive" : "archives")} it before removing the worktree:");
        if (work.HeadIsUnheld)
            warnings.WriteLine($"  commits    {tree.Head} and its history, on no branch, tag or remote ref");
        foreach (var path in plan.Tracked)
            warnings.WriteLine($"  tracked    {path}");
        foreach (var path in plan.Untracked)
            warnings.WriteLine($"  untracked  {path}");
        foreach (var path in plan.Evidence)
            warnings.WriteLine($"  evidence   {path}");
        foreach (var link in plan.Links)
            warnings.WriteLine($"  link       {link.Path} -> {link.Target} (recorded, not followed)");
        if (plan.SkippedBuildOutput > 0)
            warnings.WriteLine($"  {BuildOutputSkipped(plan)}");
        warnings.WriteLine($"  Archive: {entry}");
        warnings.WriteLine($"  Restore: dydo archive restore {Path.GetFileName(entry)}");
    }

    private IEnumerable<(string Target, WorktreeEntry? Tree)> Select(
        List<WorktreeEntry> worktrees, IReadOnlyList<string> targets, bool all)
    {
        var trees = worktrees.Select(tree => tree with { Path = Path.GetFullPath(tree.Path) }).ToList();
        if (all)
            return trees.Select(tree => (tree.Path, (WorktreeEntry?)tree));
        return targets.Select(target => (target, trees.FirstOrDefault(tree =>
            PathContainment.Same(tree.Path, Path.GetFullPath(target, currentDirectory)) || tree.Branch == target)));
    }

    private int Error(string message)
    {
        warnings.WriteLine($"archive clean: {message}");
        return ExitCodes.ToolError;
    }

    private sealed record Outcome(string Line, bool Removed, bool Failed);

    private sealed record Run(SafeDeleteRepository Repository, UncommittedArchive Archive, SafeDeleteStore Store, MergedBranchJudge Judge, bool All, bool DryRun, DateTime Now)
    {
        public HashSet<string> Written { get; } = [];
    }

    /// <summary>What removing a tree would lose now. A tree whose folder is gone holds only its HEAD.</summary>
    private sealed record Work(WorktreeEntry Tree, UncommittedSnapshot? Snapshot, ArchivePlan Plan, bool HeadIsUnheld) : IDisposable
    {
        public bool IsEmpty => Plan.IsEmpty && !HeadIsUnheld;

        public static Work Read(WorktreeEntry tree, IReadOnlyList<string> evidenceRoots, string repository)
        {
            var folder = Directory.Exists(tree.Path);
            // A commit made on the branch meanwhile is safe there; one on a detached HEAD, or on another branch, would go unseen.
            if (folder && (tree.Branch == null
                    ? SafeDeleteGit.Require(tree.Path, "rev-parse", "--verify", "HEAD") != tree.Head
                    : SafeDeleteGit.Read(tree.Path, "symbolic-ref", "-q", "HEAD").Text.Trim() != "refs/heads/" + tree.Branch))
                throw new InvalidDataException("its HEAD moved while it was being read; run this again");
            var unheld = tree.Branch == null && SafeDeleteGit.Require(repository, "for-each-ref", "--count=1", "--contains", tree.Head!,
                "refs/heads", "refs/tags", "refs/remotes").Length == 0;
            // A tree whose folder is gone has no working files: only its HEAD's own tree is left to name.
            if (!folder)
                return new Work(tree, unheld ? UncommittedSnapshot.Of(repository, tree.Head!, "", "") : null, new ArchivePlan([], [], [], [], 0), unheld);
            var snapshot = UncommittedSnapshot.Take(tree.Path, tree.Head!);
            try
            {
                return new Work(tree, snapshot, ArchivePlan.Collect(tree.Path, snapshot.Tracked, evidenceRoots), unheld);
            }
            catch
            {
                snapshot.Dispose();
                throw;
            }
        }

        // The copied files are compared with what the entry recorded, the tracked ones as trees.
        public bool Matches(Work before, string? entry)
        {
            if (Snapshot == null || before.Snapshot == null)
                return Snapshot == before.Snapshot && IsEmpty == before.IsEmpty;
            if (!Snapshot.SameTrees(before.Snapshot) || !Plan.Matches(before.Plan) || HeadIsUnheld && before.IsEmpty)
                return false;
            return entry == null || UncommittedArchive.Read(entry).Files!.Where(file => file.Kind != "tracked")
                .All(file => SafeDeletePaths.Hash(LinkSafeDelete.Extended(Path.Combine(Tree.Path, file.Path))) == file.Sha256);
        }

        public void Dispose() => Snapshot?.Dispose();
    }
}
