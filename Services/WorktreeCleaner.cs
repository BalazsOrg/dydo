namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo archive clean</c>: removes linked worktrees of the repository around <paramref name="currentDirectory"/>
/// without losing work. Uncommitted work, and commits that nothing holds once the run is over (<see cref="WorktreeWork"/>, <see cref="CommitHolders"/>), are archived first
/// (<see cref="UncommittedArchive"/>) and read again just before the removal; links inside a
/// tree are unlinked before anything recursive runs (<see cref="LinkSafeDelete"/>), and a local branch
/// is deleted only when <see cref="MergedBranchJudge"/> finds its tip merged into origin's default branch. The main
/// checkout, the tree holding the current directory, locked trees, trees in the middle of a Git operation, trees that contain another
/// worktree, trees with a submodule or another repository that holds work (<see cref="NestedRepositories"/>), trees whose dydo.json cannot be parsed and trees in use
/// are skipped with the reason. T3's trees are left to T3, with an answer that says so (<see cref="T3Worktrees"/>).
/// Prints one line per other worktree, ending with what happened to its branch. A dry run changes nothing, so it runs no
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
            var chosen = Select(repository, targets, all).ToLookup(choice => T3Worktrees.Owns(dependencies.T3, choice.Tree, FullPath(choice)));
            var t3 = chosen[true].Select(FullPath).Distinct().ToList();
            // T3's alone need no fetch, no archive and no turn at the lock.
            var code = t3.Count > 0 && !chosen[false].Any() ? ExitCodes.Success : CleanOthers(repository, [.. chosen[false]], all, dryRun);
            if (t3.Count > 0 && all) T3Worktrees.AnswerCount(output, t3.Count);
            else if (t3.Count > 0) T3Worktrees.Answer(output, t3);
            return code;
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return Error(ex.Message);
        }
    }

    private int CleanOthers(SafeDeleteRepository repository, IReadOnlyList<Choice> chosen, bool all, bool dryRun)
    {
        var archive = ArchiveCleanup.Open(repository, currentDirectory, dependencies);
        var store = new SafeDeleteStore(repository.Root, output);
        using var held = dryRun ? null : Hold(store);
        var run = new Run(repository, archive, store, new MergedBranchJudge(currentDirectory, dryRun), [.. chosen.Select(choice => choice.Tree).OfType<WorktreeEntry>()], all, dryRun, dependencies.Now().UtcDateTime);
        var problem = false;
        foreach (var (target, tree, refusal) in chosen)
        {
            var outcome = tree == null
                ? new Outcome($"skipped {target}: {refusal ?? "not a worktree of this repository"}", Removed: false, Failed: false)
                : CleanOne(tree with { Path = Path.GetFullPath(tree.Path) }, run);
            output.WriteLine(outcome.Line);
            // A named worktree that was not removed is a refusal; --all skips are expected.
            problem |= outcome.Failed || (!run.All && !outcome.Removed);
        }

        problem |= !ArchiveCleanup.Run(run.Store, run.Archive, run.Now, run.Written, run.DryRun, output, run.Planned);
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
        if (dependencies.T3.Claim(tree.Path) is { } t3)
            return tree.LeftOver(t3.Reason);
        if (tree.Locked)
            return "it is locked";
        var folder = Directory.Exists(tree.Path);
        if (!folder && run.All)
            return "its folder is missing, perhaps on a drive that is not mounted; name it to drop its registration";
        if (folder && Inside(tree, run.Repository) is { } inside)
            return $"it contains {inside}; remove or move that first";
        var record = folder ? SafeDeleteGit.Require(tree.Path, "rev-parse", "--absolute-git-dir") : WorktreeWork.Record(tree, run.Repository.Common);
        if (SafeDeleteRepository.InProgress(record) is { } operation)
            return $"a Git operation is under way there ({operation}); finish or abort it first";
        if (SafeDeleteGit.Require(folder ? tree.Path : record, "ls-files", "--unmerged").Length > 0)
            return "it has unresolved conflicts; resolve or discard them first";
        string? unknown = null;
        if (folder)
            evidenceRoots = ArchivePlan.EvidenceRoots(tree.Path, tree.Head, out unknown) ?? [];
        return unknown ?? NestedRepositories.Holding(folder ? tree.Path : null, record, !run.DryRun)
            ?? (run.DryRun || !folder ? null : dependencies.FindUse(tree.Path));
    }

    // Judged once: what the whole run deletes is known before the first tree goes.
    private static (bool Delete, string Reason) Verdict(WorktreeEntry tree, Run run)
    {
        var path = Path.GetFullPath(tree.Path);
        return run.Verdicts.TryGetValue(path, out var known) ? known : run.Verdicts[path] = JudgeBranch(tree, run);
    }

    // A tree that is skipped later keeps its branch, and one that cannot be judged may lose it: counting either only archives more.
    private static HashSet<string> Leaving(Run run) => run.Leaving ??= [.. run.Chosen.Where(tree => tree is { Branch: not null, IsMain: false, Locked: false } && MayGo(tree, run)).Select(tree => tree.Branch!)];

    private static bool MayGo(WorktreeEntry tree, Run run)
    {
        try
        {
            return Verdict(tree, run).Delete;
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return true;
        }
    }

    private static (bool Delete, string Reason) JudgeBranch(WorktreeEntry tree, Run run)
    {
        if (tree.Branch == null)
            return (false, "detached HEAD");
        var verdict = run.Judge.Judge(tree.Head!);
        bool Same(string? branch) => string.Equals(branch, tree.Branch, PathContainment.Comparison);
        if (!verdict.Delete)
            return verdict;
        // The default is merged into itself, so the judge alone would let it go.
        if (run.Defaults.Select(known => known.Branch).Append(run.Judge.DefaultBranchName).Any(Same))
            return (false, "it is or may be the default branch");
        if (run.Repository.Trees.Any(other => !PathContainment.Same(other.Path, tree.Path) && Same(other.Branch)))
            return (false, "another worktree has it checked out");
        // Origin has answered for itself, unless it failed right after the fetch.
        var asked = run.Judge.OriginAnswered ? "origin" : null;
        return run.Repository.DefaultElsewhere(tree.Branch, asked) is var (why, _) ? (false, $"{why}; delete it yourself once that is settled") : verdict;
    }

    // Another registered worktree, or the repository itself, that would be deleted with the folder.
    private static string? Inside(WorktreeEntry tree, SafeDeleteRepository repository)
    {
        if (PathContainment.Within(repository.Common, tree.Path))
            return $"the repository's git folder, {repository.Common}";
        var other = repository.Trees.FirstOrDefault(other => !PathContainment.Same(other.Path, tree.Path)
            && PathContainment.Within(other.Path, tree.Path) && Directory.Exists(other.Path));
        return other == null ? null : $"another worktree, {other.Path}";
    }

    private Outcome Remove(WorktreeEntry tree, Run run, IReadOnlyList<string> evidenceRoots)
    {
        var verdict = Verdict(tree, run);
        var holders = new CommitHolders(currentDirectory, Leaving(run), run.Judge.DefaultCopy);
        using var work = WorktreeWork.Read(tree, evidenceRoots, run.Repository.Common, holders, verdict.Delete);
        var plan = work.Plan;
        var entry = work.IsEmpty ? null : run.Archive.NewEntryPath(tree.Label, run.Now);
        Warn(work, entry, run);

        if (run.DryRun)
            return new Outcome(Describe(tree, entry, "would remove", "would archive and remove") + BuildOutputNote(plan)
                + BranchNote(tree, verdict, verdict.Delete ? "would be deleted" : "would be kept") + "; busy check not run in a dry run",
                Removed: true, Failed: false);

        if (entry != null)
        {
            try
            {
                run.Archive.Write(entry, work, run.Now);
            }
            catch (Exception ex) when (ArchiveFailure.Expected(ex))
            {
                return Failure(tree, $"archiving its work failed, so nothing was removed: {ex.Message}");
            }

            run.Written.Add(entry);
        }

        dependencies.Checkpoint("before-clean-delete");
        var archived = entry == null ? "" : $"; its work so far is archived in {entry}";
        using (var now = WorktreeWork.Read(tree, evidenceRoots, run.Repository.Common, holders, verdict.Delete))
            if (!now.Matches(work, entry))
                return Failure(tree, "it changed while it was being archived, so nothing was removed; run this again" + archived);
        if (DeletionProblem(tree.Path) is { } problem)
            return new Outcome($"failed {WorktreeEntry.OneLine(tree.Path)}: it could not be removed completely: {WorktreeEntry.OneLine(problem)}"
                + (entry == null ? "" : $"; all its work is archived in {entry}") + BranchNote(tree, (false, "worktree not removed, or only in part"), "kept"), Removed: false, Failed: true);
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
    private string? DeletionProblem(string path)
    {
        try
        {
            return DeleteWorktree(path) ? null : "its folder is still there";
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return ex.Message;
        }
    }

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
        entry == null ? $"{plain} {WorktreeEntry.OneLine(tree.Path)}" : $"{archived} {WorktreeEntry.OneLine(tree.Path)} -> {entry}";

    private static string BuildOutputNote(ArchivePlan plan) =>
        plan.SkippedBuildOutput == 0 ? "" : $"; {BuildOutputSkipped(plan)}";

    private static string BuildOutputSkipped(ArchivePlan plan) =>
        $"{plan.SkippedBuildOutput} build-output file(s) under agents/ not archived (bin, obj, node_modules, .vs)";

    private static string BranchNote(WorktreeEntry tree, (bool Delete, string Reason) verdict, string outcome) =>
        tree.Branch == null ? "; no branch (detached HEAD)" : $"; branch {WorktreeEntry.OneLine(tree.Branch)} {outcome} ({WorktreeEntry.OneLine(verdict.Reason)})";

    private void Warn(WorktreeWork work, string? entry, Run run)
    {
        var (path, plan) = (WorktreeEntry.OneLine(work.Tree.Path), work.Plan);
        if (entry == null && plan.LeftOut.Count == 0)
            return;
        var kept = run.DryRun ? "would archive" : "archives";
        var held = plan.IsEmpty ? "commits that nothing else would keep; dydo archive clean {0} them" : "uncommitted work; dydo archive clean {0} it";
        warnings.WriteLine(entry == null
            ? $"WARNING: {path} holds ignored files that dydo archive clean does not archive; they go with the worktree:"
            : $"WARNING: {path} holds {held.Replace("{0}", kept, StringComparison.Ordinal)} before removing the worktree:");
        Name("commit     ", work.Commits, " and its history");
        Name("tracked    ", plan.Tracked);
        Name("untracked  ", plan.Untracked);
        Name("evidence   ", plan.Evidence);
        Name("ignored    ", plan.Ignored);
        Name("link       ", plan.Links.Select(link => $"{link.Path} -> {link.Target}"), " (recorded, not followed)");
        Name("NOT KEPT   ", plan.LeftOut);
        if (plan.SkippedBuildOutput > 0)
            warnings.WriteLine($"  {BuildOutputSkipped(plan)}");
        if (plan.LeftOut.Count > 0)
            warnings.WriteLine(NestedRepositories.Any(work.Tree.Path)
                ? "  To keep any of these, copy it out first; dydo archive worktree does not take a worktree with a repository inside"
                : $"  To keep every file: dydo archive worktree {path}");
        if (entry == null)
            return;
        var bytes = UncommittedArchive.SizeOf(work.Tree.Path, plan);
        Name("PUSHES OUT ", run.Archive.PushedOutBy(run.Planned + bytes, run.Now, run.Written), " (clean.archiveSizeCapMb is reached; raise it to keep this entry)");
        run.Planned += run.DryRun ? bytes : 0;
        warnings.WriteLine($"  Archive: {entry}");
        warnings.WriteLine($"  Restore: dydo archive restore {Path.GetFileName(entry)}");
    }

    private void Name(string kind, IEnumerable<string> items, string note = "")
    {
        foreach (var item in items)
            warnings.WriteLine($"  {kind}{WorktreeEntry.OneLine(item)}{note}");
    }

    private string FullPath(Choice choice) => Path.GetFullPath(choice.Tree?.Path ?? choice.Target, currentDirectory);

    private IEnumerable<Choice> Select(SafeDeleteRepository repository, IReadOnlyList<string> targets, bool all)
    {
        if (all)
            return repository.Trees.Select(tree => new Choice(tree.Path, tree, null));
        return targets.Select(target =>
        {
            var (tree, refusal) = repository.TreeAt(Path.GetFullPath(target, currentDirectory));
            return new Choice(target, tree ?? repository.Trees.FirstOrDefault(tree => tree.Branch == target), refusal);
        });
    }

    private int Error(string message)
    {
        warnings.WriteLine($"archive clean: {message}");
        return ExitCodes.ToolError;
    }

    /// <summary>What a target named: a worktree of this repository, or why it is none.</summary>
    private sealed record Choice(string Target, WorktreeEntry? Tree, string? Refusal);

    private sealed record Outcome(string Line, bool Removed, bool Failed);

    private sealed record Run(SafeDeleteRepository Repository, UncommittedArchive Archive, SafeDeleteStore Store, MergedBranchJudge Judge, IReadOnlyList<WorktreeEntry> Chosen, bool All, bool DryRun, DateTime Now)
    {
        public HashSet<string> Written { get; } = [];

        /// <summary>Read before this run's fetch, which can make Git name a default, so a dry run and a real one protect the same branches.</summary>
        public IReadOnlyList<(string Branch, string Said)> Defaults { get; } = Repository.DefaultBranches();

        public Dictionary<string, (bool Delete, string Reason)> Verdicts { get; } = [];

        /// <summary>The branches this run deletes, once <see cref="Leaving(Run)"/> has judged every tree.</summary>
        public HashSet<string>? Leaving { get; set; }

        /// <summary>What a dry run would have archived so far, in bytes.</summary>
        public long Planned { get; set; }
    }
}
