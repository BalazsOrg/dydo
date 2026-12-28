namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// The Git repositories that go when a worktree does: its submodules, untracked and ignored clones, in build output
/// too, one begun in a folder it tracks, the same inside each of those, and the git directories of submodules that are not checked out now, which git
/// keeps in its record of the worktree. One that holds work its remotes lack (<see cref="InnerRepository"/>) keeps the worktree; a clone that
/// can be fetched again, as dependency managers make, does not.
/// </summary>
internal static class NestedRepositories
{
    /// <summary>
    /// Why the worktree must stay, naming the first repository whose removal would lose work, or null. <paramref name="worktree"/>
    /// is null when its folder is gone; <paramref name="record"/> is git's own folder for it.
    /// </summary>
    public static string? Holding(string? worktree, string record, bool askRemotes)
    {
        var (found, stored, going) = All(worktree, record);
        return found.Select(inner => Held(inner, going, askRemotes)).FirstOrDefault(held => held != null)
            ?? stored.Select(folder => Told($"git still keeps a submodule that is not checked out, in {folder}, which",
                new InnerRepository(folder, stored: true, going).Work(askRemotes), "save that from there first")).FirstOrDefault(held => held != null)
            ?? (worktree != null && Unlisted(new DirectoryInfo(worktree), "").FirstOrDefault() is { } unlisted
                ? $"it contains {unlisted}, which is no repository that Git accepts, and Git lists nothing in it; move or delete it first" : null);
    }

    /// <summary>
    /// The commits that only a log of a repository inside names, such as an amended one, and the state of each repository.
    /// Those commits are no work that must be pushed first, so they do not keep the worktree, but they go with it.
    /// </summary>
    public static (IReadOnlyList<string> OnlyLogged, IReadOnlyList<string> State) Read(string? worktree, string record)
    {
        var (found, stored, going) = All(worktree, record);
        var repositories = found.Where(inner => inner.IsRepository).Select(inner => (inner.Path, Repository: new InnerRepository(inner.Folder, stored: false, going)))
            .Concat(stored.Select(folder => (Path: folder, Repository: new InnerRepository(folder, stored: true, going)))).ToList();
        return ([.. repositories.SelectMany(inner => inner.Repository.OnlyLogged().Select(commit => $"{inner.Path}: commit {commit}, which only its log names"))],
            [.. found.Where(inner => !inner.IsRepository).Select(inner => inner.Path), .. repositories.Select(inner => $"{inner.Path}\n{inner.Repository.State()}")]);
    }

    private static (List<Inner> Found, List<string> Stored, string[] Going) All(string? worktree, string record)
    {
        var found = worktree == null ? [] : In(worktree, "").ToList();
        // Git answers with real paths, so the worktree's real path counts beside the one it is registered at.
        string[] going = worktree == null ? [record] : [worktree, SafeDeleteGit.Require(worktree, "rev-parse", "--show-toplevel"), record];
        var checkedOut = found.Where(inner => inner.IsRepository).Select(inner => Path.GetFullPath(SafeDeleteGit.Require(inner.Folder, "rev-parse", "--absolute-git-dir"))).ToList();
        var stored = checkedOut.Where(directory => going.Any(root => PathContainment.Within(directory, root))).Append(record)
            .SelectMany(directory => Stored(Path.Combine(directory, "modules"))).Distinct().Except(checkedOut).ToList();
        return (found, stored, going);
    }

    // Git passes over everything named .git, also where no repository is.
    private static IEnumerable<string> Unlisted(DirectoryInfo folder, string path)
    {
        if (path.Length > 0 && Path.Exists(Path.Combine(folder.FullName, ".git")) && !IsRepository(folder.FullName))
            yield return path + ".git";
        foreach (var child in folder.EnumerateDirectories().Where(child => !LinkSafeDelete.IsLink(child) && !child.Name.Equals(".git", PathContainment.Comparison)))
            foreach (var found in Unlisted(child, $"{path}{child.Name}/"))
                yield return found;
    }

    private static string? Held(Inner inner, string[] going, bool askRemotes)
    {
        var name = inner.Submodule ? $"submodule {inner.Path}" : $"it contains another Git repository, {inner.Path}, which";
        if (!inner.IsRepository)
            return $"{name} is not set up, but its folder holds files, which Git does not list; move them out first";
        return Told(name, new InnerRepository(inner.Folder, stored: false, going).Work(askRemotes),
            inner.Submodule ? "commit and push it, or clean it, first" : "commit and push that, or move it out, first");
    }

    private static string? Told(string name, (string? Problem, string? Advice) work, string usual) =>
        work.Problem == null ? null : $"{name} {work.Problem}; {work.Advice ?? usual}";

    /// <summary>Whether a submodule or another repository is inside, which <c>dydo archive worktree</c> does not take.</summary>
    public static bool Any(string worktree) => In(worktree, "").Any();

    /// <summary>What the submodules ignore, build output apart. It goes with the worktree, and nothing archives it.</summary>
    public static IEnumerable<string> IgnoredInSubmodules(string worktree) =>
        Submodules(worktree).Where(path => IsRepository(Path.Combine(worktree, path))).SelectMany(path =>
        {
            var folder = Path.Combine(worktree, path);
            var build = new BuildOutput(folder);
            return ArchivePlan.IgnoredIn(folder).Where(entry => !build.Is(entry)).Concat(IgnoredInSubmodules(folder))
                .Select(entry => $"{path}/{entry}");
        });

    // Git lists an untracked repository as one folder and an ignored folder without looking inside. It says nothing of what is
    // in a submodule's folder, or of a repository in a folder that holds tracked files.
    private static IEnumerable<Inner> In(string repository, string prefix)
    {
        foreach (var path in Submodules(repository))
        {
            var folder = new DirectoryInfo(Path.Combine(repository, path));
            if (!folder.Exists || !folder.EnumerateFileSystemInfos().Any())
                continue;
            var set = IsRepository(folder.FullName);
            yield return new Inner(prefix + path, folder.FullName, Submodule: true, set);
            foreach (var found in set ? In(folder.FullName, $"{prefix}{path}/") : [])
                yield return found;
        }

        var others = GitRunner.Run(repository, "ls-files", "--others", "--exclude-standard", "-z");
        foreach (var path in Listed(others).Concat(Listed(ArchivePlan.IgnoredTops(repository))).Where(path => path.EndsWith('/')).Concat(TrackedFoldersWithAGitOfTheirOwn(repository)))
            foreach (var found in Under(new DirectoryInfo(Path.Combine(repository, path)), prefix + path))
                yield return found;
    }

    private static IEnumerable<Inner> Under(DirectoryInfo folder, string path)
    {
        if (!folder.Exists || LinkSafeDelete.IsLink(folder))
            yield break;
        var repository = IsRepository(folder.FullName);
        if (repository)
            yield return new Inner(path, folder.FullName, Submodule: false, IsRepository: true);
        // Its own listing leaves out what it tracks, such as a repository kept as test data. A bare one lists nothing.
        var listed = repository && SafeDeleteGit.Read(folder.FullName, "rev-parse", "--show-cdup") is { Ok: true } up && up.Text.Trim().Length == 0
            && SafeDeleteGit.Read(folder.FullName, "rev-parse", "--is-inside-work-tree").Text.Trim() == "true";
        foreach (var found in listed ? In(folder.FullName, path)
                     : folder.EnumerateDirectories().Where(child => child.Name != ".git").SelectMany(child => Under(child, $"{path}{child.Name}/")))
            yield return found;
    }

    // Submodules' names can hold slashes, and each can keep submodules of its own.
    private static IEnumerable<string> Stored(string modules)
    {
        var folder = new DirectoryInfo(modules);
        if (!folder.Exists || LinkSafeDelete.IsLink(folder))
            yield break;
        foreach (var child in folder.EnumerateDirectories())
        {
            var repository = IsRepository(child.FullName);
            if (repository)
                yield return child.FullName;
            foreach (var found in Stored(repository ? Path.Combine(child.FullName, "modules") : child.FullName))
                yield return found;
        }
    }

    private static IEnumerable<string> Submodules(string repository) =>
        Listed(GitRunner.Run(repository, "ls-files", "--stage", "-z")).Where(entry => entry.StartsWith("160000 ", StringComparison.Ordinal))
            .Select(entry => entry[(entry.IndexOf('\t') + 1)..]).Where(path => ArchivePlan.LinkOnPath(repository, path) == null);

    private static IEnumerable<string> TrackedFoldersWithAGitOfTheirOwn(string repository)
    {
        var folders = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in Listed(GitRunner.Run(repository, "ls-files", "-z")))
            for (var end = path.LastIndexOf('/'); end > 0 && folders.Add(path[..(end + 1)]); end = path.LastIndexOf('/', end - 1))
            {
            }

        return folders.Where(folder => Path.Exists(Path.Combine(repository, folder, ".git")) && ArchivePlan.LinkOnPath(repository, folder) == null);
    }

    private static string[] Listed(GitResult result) =>
        result.Ok ? result.Entries : throw new InvalidDataException($"git could not list its files: {result.ErrorLine}");

    // A .git of its own that git accepts, or a bare repository; a folder that only looks like one is ordinary files.
    private static bool IsRepository(string folder)
    {
        var own = Path.Combine(folder, ".git");
        if (!Path.Exists(own) && !(File.Exists(Path.Combine(folder, "HEAD")) && Directory.Exists(Path.Combine(folder, "objects"))))
            return false;
        return SafeDeleteGit.Read(folder, "rev-parse", "--resolve-git-dir", Path.Exists(own) ? own : folder).Ok;
    }

    private sealed record Inner(string Path, string Folder, bool Submodule, bool IsRepository);
}
