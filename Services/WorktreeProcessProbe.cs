namespace DynaDocs.Services;

internal static class WorktreeProcessProbe
{
    private static readonly StringComparison PathComparison = PlatformPathComparison();

    public static string? FindUse(string worktree)
    {
        if (OperatingSystem.IsWindows())
            return RenameProbe(worktree);
        if (OperatingSystem.IsLinux())
            return ProcScan(worktree, "/proc");
        return null;
    }

    internal static string? RenameProbe(string worktree) =>
        RenameProbe(worktree, Directory.Move, TimeSpan.FromMilliseconds(100));

    internal static string? RenameProbe(string worktree, Action<string, string> move, TimeSpan retryPause)
    {
        var probe = worktree.TrimEnd('\\', '/') + ".dydo-clean-probe-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            move(worktree, probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "a running process is using it (the folder cannot be renamed)";
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                move(probe, worktree);
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == RestoreAttempts)
                    throw new ProbeStrandedException(probe, ex.Message);
                Thread.Sleep(retryPause * attempt);
            }
        }
    }

    private const int RestoreAttempts = 5;

    internal static string? ProcScan(string worktree, string procRoot)
    {
        var root = worktree.TrimEnd('\\', '/');
        foreach (var process in Directory.EnumerateDirectories(procRoot))
        {
            if (!int.TryParse(Path.GetFileName(process), out var pid) || pid == Environment.ProcessId)
                continue;
            var cwd = ReadLink(Path.Combine(process, "cwd"))?.TrimEnd('\\', '/');
            if (cwd != null && (string.Equals(cwd, root, PathComparison)
                    || cwd.StartsWith(root + Path.DirectorySeparatorChar, PathComparison)))
                return $"a running process (pid {pid}) has its working directory inside";
        }

        return null;
    }

    private static StringComparison PlatformPathComparison() =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string? ReadLink(string link)
    {
        try
        {
            return new DirectoryInfo(link).LinkTarget;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
