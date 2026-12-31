namespace DynaDocs.Services;

using DynaDocs.Models;

internal static class ArchiveCleanup
{
    public static UncommittedArchive OpenToRead(SafeDeleteRepository repository) => new(repository.Common, long.MaxValue, _ => { });

    public static UncommittedArchive Open(SafeDeleteRepository repository, string directory, SafeDeleteDependencies dependencies)
    {
        var megabytes = new ConfigService().LoadConfigStrict(directory)?.Clean?.ArchiveSizeCapMb ?? CleanConfig.DefaultArchiveSizeCapMb;
        if (megabytes <= 0)
            throw new InvalidDataException("dydo.json clean.archiveSizeCapMb must be a positive whole number of megabytes.");
        return new UncommittedArchive(repository.Common, megabytes * 1024L * 1024L, dependencies.Checkpoint);
    }

    public static bool Run(SafeDeleteStore store, UncommittedArchive uncommitted, DateTime utcNow, bool dryRun, TextWriter output)
    {
        try
        {
            foreach (var pruned in uncommitted.Prune(utcNow, dryRun))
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
