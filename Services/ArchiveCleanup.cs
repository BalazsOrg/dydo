namespace DynaDocs.Services;

using DynaDocs.Models;

/// <summary>
/// The archive's one cleanup, run by every real <c>dydo archive branch</c>, <c>worktree</c> and <c>clean</c>:
/// verified branch and worktree entries go past their 30 days, uncommitted-work entries past their 90 days, or a day old and past the size cap.
/// </summary>
internal static class ArchiveCleanup
{
    /// <summary>The uncommitted-work archive for listing and restoring, which need no settings.</summary>
    public static UncommittedArchive OpenToRead(SafeDeleteRepository repository) => new(repository.Common, long.MaxValue, _ => { });

    /// <summary>The uncommitted-work archive with the cap the nearest dydo.json sets; throws when that setting is unusable.</summary>
    public static UncommittedArchive Open(SafeDeleteRepository repository, string directory, SafeDeleteDependencies dependencies)
    {
        var megabytes = new ConfigService().LoadConfigStrict(directory)?.Clean?.ArchiveSizeCapMb ?? CleanConfig.DefaultArchiveSizeCapMb;
        if (megabytes <= 0)
            throw new InvalidDataException("dydo.json clean.archiveSizeCapMb must be a positive whole number of megabytes.");
        return new UncommittedArchive(repository.Common, megabytes * 1024L * 1024L, dependencies.Checkpoint);
    }

    /// <summary>Cleans both folders, printing each entry that goes; false, with the reason printed, when one could not be read.</summary>
    public static bool Run(SafeDeleteStore store, UncommittedArchive uncommitted, DateTime utcNow, IReadOnlySet<string> keep, bool dryRun, TextWriter output, long planned = 0)
    {
        try
        {
            // Read first: it refuses a linked folder before anything is purged.
            foreach (var pruned in uncommitted.Prune(utcNow, keep, dryRun, planned))
                output.WriteLine($"{(dryRun ? "would prune" : "pruned")} archive entry {pruned}");
            if (!dryRun)
                store.Purge(new DateTimeOffset(utcNow, TimeSpan.Zero));
            return true;
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            output.WriteLine($"archive not pruned: {ex.Message}");
            return false;
        }
    }
}
