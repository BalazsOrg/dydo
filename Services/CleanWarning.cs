namespace DynaDocs.Services;

/// <summary>What <c>dydo archive clean</c> tells about one worktree besides its line: everything it archives, and everything that goes without a copy.</summary>
internal sealed class CleanWarning(TextWriter warnings)
{
    public void Print(WorktreeWork work, string? entry, bool dryRun)
    {
        var (path, plan) = (WorktreeEntry.OneLine(work.Tree.Path), work.Plan);
        if (entry == null && plan.LeftOut.Count == 0)
            return;
        warnings.WriteLine($"WARNING: {path} holds {Holds(entry, plan, dryRun ? "would archive" : "archives")}");
        Name("commit     ", work.Commits, " and its history");
        Name("tracked    ", plan.Tracked);
        Name("untracked  ", plan.Untracked);
        Name("evidence   ", plan.Evidence);
        Name("ignored    ", plan.Ignored);
        Name("link       ", plan.Links.Select(link => $"{link.Path} -> {link.Target}"), " (recorded, not followed)");
        Name("NOT KEPT   ", plan.LeftOut);
        if (plan.SkippedBuildOutput > 0)
            warnings.WriteLine($"  {UnderAgents(plan)}");
        if (plan.LeftOut.Count > 0)
            warnings.WriteLine(NestedRepositories.Any(work.Tree.Path)
                ? "  To keep any of these, copy it out first; dydo archive worktree does not take a worktree with a repository inside"
                : $"  To keep every file: dydo archive worktree {path}");
        if (entry == null)
            return;
        warnings.WriteLine($"  Archive: {entry}");
        warnings.WriteLine($"  Restore: dydo archive restore {Path.GetFileName(entry)}");
    }

    /// <summary>The build output that goes, for the worktree's own line.</summary>
    public static string BuildOutputNote(ArchivePlan plan)
    {
        const int named = 3;
        var folders = plan.BuildFolders;
        var more = folders.Count > named ? $" and {folders.Count - named} more" : "";
        return (folders.Count == 0 ? "" : $"; build output not archived: {WorktreeEntry.OneLine(string.Join(", ", folders.Take(named)))}{more}")
            + (plan.SkippedBuildOutput == 0 ? "" : $"; {UnderAgents(plan)}");
    }

    private static string Holds(string? entry, ArchivePlan plan, string archives)
    {
        if (entry == null)
            return "things that dydo archive clean does not archive; they go with the worktree:";
        return plan.IsEmpty ? $"commits that nothing else would keep; dydo archive clean {archives} them before removing the worktree:"
            : $"uncommitted work; dydo archive clean {archives} it before removing the worktree:";
    }

    private static string UnderAgents(ArchivePlan plan) =>
        $"{plan.SkippedBuildOutput} build-output file(s) under agents/ not archived (bin, obj, node_modules, .vs)";

    private void Name(string kind, IEnumerable<string> items, string note = "")
    {
        foreach (var item in items)
            warnings.WriteLine($"  {kind}{WorktreeEntry.OneLine(item)}{note}");
    }
}
