namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// <c>dydo archive clean</c>: removes linked worktrees of the repository around <paramref name="currentDirectory"/>
/// without losing work. Uncommitted work, and commits that nothing holds once the run is over (<see cref="WorktreeWork"/>, <see cref="CommitHolders"/>), are archived first
/// (<see cref="UncommittedArchive"/>) and read again just before the removal, which <see cref="LinkedWorktree"/> does. A local branch
/// is deleted only when <see cref="MergedBranchJudge"/> finds its tip merged into origin's default branch. The main
/// checkout, the tree holding the current directory, locked trees, whatever took a tree's place at its path, trees in the middle of a Git operation, trees that contain another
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
        GitRunner.ForgetTheCallersRepository();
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
        try
        {
            foreach (var (target, tree, refusal) in chosen)
            {
                var outcome = tree == null
                    ? new Outcome($"skipped {target}: {refusal ?? "not a worktree of this repository"}", Removed: false, Failed: false)
                    : CleanOne(tree with { Path = Path.GetFullPath(tree.Path) }, run);
                output.WriteLine(outcome.Line);
                // A named worktree that was not removed is a refusal; --all skips are expected.
                problem |= outcome.Failed || (!run.All && !outcome.Removed);
            }
        }
        finally
        {
            foreach (var started in run.Started.Values)
                LinkedWorktree.Unmark(started.Mark);
        }

        problem |=!ArchiveCleanup.Run(run.Store, run.Archive, run.Now, run.DryRun, output);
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
            return skip == null ? Remove(tree, run, evidenceRoots) : Skipped(tree, skip);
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
        if (PathContainment.Within(PathContainment.Real(currentDirectory), PathContainment.Real(tree.Path)))
            return "the current directory is inside it";
        if (dependencies.T3.Claim(tree.Path) is { } t3)
            return tree.LeftOver(t3.Reason);
        if (Unfit(tree, run, out var record) is { } unfit)
            return unfit;
        var folder = Directory.Exists(tree.Path);
        if (!folder && run.All)
            return "its folder is missing, perhaps on a drive that is not mounted; name it to drop its registration";
        string? unknown = null;
        if (folder)
            evidenceRoots = ArchivePlan.EvidenceRoots(tree.Path, tree.Head, out unknown) ?? [];
        return unknown ?? Untakeable(tree, run, record)
            ?? (run.DryRun || !folder ? null : dependencies.FindUse(PathContainment.Real(tree.Path)));
    }

    // Work that no archive takes.
    private static string? Untakeable(WorktreeEntry tree, Run run, string record)
    {
        var folder = Directory.Exists(tree.Path);
        if (SafeDeleteRepository.InProgress(record) is { } operation)
            return $"a Git operation is under way there ({operation}); finish or abort it first";
        if (SafeDeleteGit.Require(folder ? tree.Path : record, "ls-files", "--unmerged").Length > 0)
            return "it has unresolved conflicts; resolve or discard them first";
        return NestedRepositories.Holding(folder ? tree.Path : null, record, !run.DryRun);
    }

    // Asked before every step that relies on it: the fetch, the archive and the trees before this one take their time. What
    // was refused when the run began stays refused, since the branches were counted that way.
    private static string? Unfit(WorktreeEntry tree, Run run, out string record, bool askGit = true)
    {
        var started = run.Started[tree.Path];
        (record, var refusal) = tree.Locked ? ("", "it is locked") : LinkedWorktree.Prove(tree.Path, run.Repository.Common, askGit);
        var same = record == started.Record && Directory.Exists(tree.Path) == started.Folder && (run.DryRun || File.Exists(started.Mark));
        return started.Refusal ?? refusal ?? (same ? null : "it was moved or replaced while this ran; look at what is there now, then run this again");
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
        // Origin has answered for itself, unless it did not say which branch is its default.
        var asked = run.Judge.OriginAnswered ? "origin" : null;
        return run.Repository.DefaultElsewhere(tree.Branch, asked) is var (why, _) ? (false, $"{why}; delete it yourself once that is settled") : verdict;
    }

    private Outcome Remove(WorktreeEntry tree, Run run, IReadOnlyList<string> evidenceRoots)
    {
        var verdict = Verdict(tree, run);
        var holders = new CommitHolders(currentDirectory, Leaving(run), run.Judge.DefaultCopy);
        if (Unfit(tree, run, out _) is { } unfit)
            return Skipped(tree, unfit);
        WorktreeWork Read() => WorktreeWork.Read(tree, evidenceRoots, run.Repository.Common, holders, verdict.Delete);
        using var work = Read();
        var plan = work.Plan;
        var entry = work.IsEmpty ? null : run.Archive.NewEntryPath(tree.Label, run.Now);
        if (entry != null && (run.Archive.NoRoomFor(tree.Path, plan, run.Planned, run.Now) ?? NoSpaceFor(tree.Path, plan, run.Repository.Common)) is { } full)
            return Skipped(tree, full);
        new CleanWarning(warnings).Print(work, entry, run.DryRun);
        run.Planned += run.DryRun ? UncommittedArchive.SizeOf(tree.Path, plan) : 0;

        if (run.DryRun)
            return new Outcome(Describe(tree, entry, "would remove", "would archive and remove") + CleanWarning.BuildOutputNote(plan)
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
        }

        dependencies.Checkpoint("before-clean-delete");
        return Delete(tree, run, verdict, work, entry, Read);
    }

    // What was archived must still be all there is, and the tree still the one that was read.
    private Outcome Delete(WorktreeEntry tree, Run run, (bool Delete, string Reason) verdict, WorktreeWork work, string? entry, Func<WorktreeWork> read)
    {
        var archived = entry == null ? "" : $"; its work so far is archived in {entry}";
        if ((Unfit(tree, run, out var record) ?? Untakeable(tree, run, record)) is { } changed)
            return Skipped(tree, changed + archived);
        // Last, so that a writer has the least time to go unseen. That the repositories inside are as at the first read says that what
        // their remotes were asked about just now is still all they hold.
        using (var now = read())
            if (!now.Matches(work, entry))
                return Failure(tree, "it changed while it was being archived, so nothing was removed; run this again" + archived);
        if (Unfit(tree, run, out _, askGit: false) is { } late)
            return Skipped(tree, late + archived);
        if (LinkedWorktree.Remove(currentDirectory, tree.Path, record) is { } problem)
            return new Outcome($"failed {WorktreeEntry.OneLine(tree.Path)}: {WorktreeEntry.OneLine(problem)}"
                + (entry == null ? "" : $"; all its work is archived in {entry}") + BranchNote(tree, (false, "worktree not removed, or only in part"), "kept"), Removed: false, Failed: true);
        return new Outcome(Describe(tree, entry, "removed", "archived and removed") + CleanWarning.BuildOutputNote(work.Plan)
            + BranchFate(tree, verdict), Removed: true, Failed: false);
    }

    // Not git branch -d: that asks whether the branch is merged here, and takes one that moved since origin was asked about it.
    private string BranchFate(WorktreeEntry tree, (bool Delete, string Reason) verdict)
    {
        if (!verdict.Delete)
            return BranchNote(tree, verdict, "kept");
        if (LinkedWorktree.DeleteBranch(currentDirectory, tree.Branch!, tree.Head!) is { } kept)
            return BranchNote(tree, (false, kept), "kept");
        SafeDeleteGit.Read(currentDirectory, "config", "--remove-section", "branch." + tree.Branch);
        return BranchNote(tree, verdict, "deleted");
    }

    private static Outcome Skipped(WorktreeEntry tree, string reason) =>
        new($"skipped {WorktreeEntry.OneLine(tree.Path)}: {WorktreeEntry.OneLine(reason)}{Kept(tree)}", Removed: false, Failed: false);

    // Said before the copy starts, and in a dry run too.
    private string? NoSpaceFor(string path, ArchivePlan plan, string volume)
    {
        var size = UncommittedArchive.SizeOf(path, plan);
        try
        {
            var free = dependencies.Space(volume).Available;
            return size <= free ? null
                : $"its uncommitted work takes {UncommittedArchive.Megabytes(size)}, and the disk that holds the archive has {UncommittedArchive.Megabytes(free)} free; free some, or commit or move large files, and run this again";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not every volume can be told, such as a network path. A copy that does not fit there fails, and nothing is removed.
            return null;
        }
    }

    private static Outcome Failure(WorktreeEntry tree, string reason) =>
        new($"failed {WorktreeEntry.OneLine(tree.Path)}: {WorktreeEntry.OneLine(reason)}{Kept(tree)}", Removed: false, Failed: true);

    // A tree that stays keeps its branch too.
    private static string Kept(WorktreeEntry tree) => BranchNote(tree, (false, "worktree not removed"), "kept");

    private static string Describe(WorktreeEntry tree, string? entry, string plain, string archived) =>
        entry == null ? $"{plain} {WorktreeEntry.OneLine(tree.Path)}" : $"{archived} {WorktreeEntry.OneLine(tree.Path)} -> {entry}";

    private static string BranchNote(WorktreeEntry tree, (bool Delete, string Reason) verdict, string outcome) =>
        tree.Branch == null ? "; no branch (detached HEAD)" : $"; branch {WorktreeEntry.OneLine(tree.Branch)} {outcome} ({WorktreeEntry.OneLine(verdict.Reason)})";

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

    /// <summary>A worktree as the run found it. A dry run, which removes nothing, leaves no mark in git's record of it.</summary>
    private sealed record Start(string Record, string? Refusal, bool Folder, string? Mark)
    {
        public static Start At(string path, string common, bool dryRun)
        {
            var (record, refusal) = LinkedWorktree.Prove(path, common);
            var folder = Directory.Exists(path);
            try
            {
                return new Start(record, refusal, folder, refusal != null || dryRun ? null : LinkedWorktree.Mark(record));
            }
            catch (Exception ex) when (ArchiveFailure.Expected(ex))
            {
                return new Start(record, $"git's record of it cannot be written: {ex.Message}", folder, null);
            }
        }
    }

    private sealed record Run(SafeDeleteRepository Repository, UncommittedArchive Archive, SafeDeleteStore Store, MergedBranchJudge Judge, IReadOnlyList<WorktreeEntry> Chosen, bool All, bool DryRun, DateTime Now)
    {
        /// <summary>Read before this run's fetch, which can make Git name a default, so a dry run and a real one protect the same branches.</summary>
        public IReadOnlyList<(string Branch, string Said)> Defaults { get; } = Repository.DefaultBranches();

        /// <summary>Which worktree stood at each path when the run began; what is removed is that one.</summary>
        public IReadOnlyDictionary<string, Start> Started { get; } = Chosen.Select(tree => Path.GetFullPath(tree.Path)).Distinct()
            .ToDictionary(path => path, path => Start.At(path, Repository.Common, DryRun));

        public Dictionary<string, (bool Delete, string Reason)> Verdicts { get; } = [];

        /// <summary>The branches this run deletes, once <see cref="Leaving(Run)"/> has judged every tree.</summary>
        public HashSet<string>? Leaving { get; set; }

        /// <summary>What a dry run would have archived so far, in bytes.</summary>
        public long Planned { get; set; }
    }
}
