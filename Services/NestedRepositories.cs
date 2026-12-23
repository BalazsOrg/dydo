namespace DynaDocs.Services;

/// <summary>
/// Git repositories of their own inside a worktree, untracked or ignored, in build output too. No archive here holds
/// their commits, so one that has something its remotes lack keeps the worktree; a clone that can be fetched again,
/// as dependency managers make, does not.
/// </summary>
internal static class NestedRepositories
{
    /// <summary>The first repository whose removal would lose work, with why, or null.</summary>
    public static string? Holding(string worktree, bool askRemotes)
    {
        var untracked = GitRunner.Run(worktree, "ls-files", "--others", "--exclude-standard", "-z");
        var ignored = ArchivePlan.IgnoredTops(worktree);
        if (new[] { untracked, ignored }.FirstOrDefault(result => !result.Ok) is { } failed)
            throw new InvalidDataException($"git could not list its files: {failed.Error}");
        // Git lists an untracked repository as one folder, and an ignored folder without looking inside.
        return untracked.Entries.Concat(ignored.Entries).Where(path => path.EndsWith('/'))
            .SelectMany(path => In(new DirectoryInfo(Path.Combine(worktree, path)), path))
            .Select(path => (Path: path, Problem: SubmoduleWork.Problem(Path.Combine(worktree, path), askRemotes)))
            .Where(repository => repository.Problem != null)
            .Select(repository => $"another Git repository, {repository.Path}, which {repository.Problem}").FirstOrDefault();
    }

    private static IEnumerable<string> In(DirectoryInfo folder, string path)
    {
        if (!folder.Exists || LinkSafeDelete.IsLink(folder))
            yield break;
        if (IsRepository(folder.FullName))
            yield return path;
        foreach (var child in folder.EnumerateDirectories().Where(child => child.Name != ".git"))
            foreach (var found in In(child, $"{path}{child.Name}/"))
                yield return found;
    }

    // A .git of its own that git accepts, or a bare repository; a folder that only looks like one is ordinary files.
    private static bool IsRepository(string folder)
    {
        var own = Path.Combine(folder, ".git");
        if (!Path.Exists(own) && !(File.Exists(Path.Combine(folder, "HEAD")) && Directory.Exists(Path.Combine(folder, "objects"))))
            return false;
        return SafeDeleteGit.Read(folder, "rev-parse", "--resolve-git-dir", Path.Exists(own) ? own : folder).Ok;
    }
}
