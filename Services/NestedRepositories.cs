namespace DynaDocs.Services;

using System.Text.Unicode;
using DynaDocs.Utils;

internal static class NestedRepositories
{
    public static string? Holding(string? worktree, string record, bool askRemotes)
    {
        var (found, stored, going) = All(worktree, record);
        return found.Select(inner => Held(inner, going, askRemotes)).FirstOrDefault(held => held != null)
            ?? stored.Select(folder => Told($"git still keeps a submodule that is not checked out, in {folder}, which",
                new InnerRepository(folder, stored: true, going).Work(askRemotes), "save that from there first")).FirstOrDefault(held => held != null)
            ?? (worktree != null && Unlisted(new DirectoryInfo(worktree), "").FirstOrDefault() is { } unlisted
                ? $"it contains {unlisted}, which is no repository that Git accepts, and Git lists nothing in it; move or delete it first" : null);
    }

    public static (IReadOnlyList<string> LeftOut, IReadOnlyList<string> State) Read(string? worktree, string record)
    {
        var (found, stored, going) = All(worktree, record);
        var repositories = found.Where(inner => inner.IsRepository).Select(inner => (inner.Path, Repository: new InnerRepository(inner.Folder, stored: false, going)))
            .Concat(stored.Select(folder => (Path: folder, Repository: new InnerRepository(folder, stored: true, going)))).ToList();
        return ([.. found.Where(inner => inner.HasWorktree).SelectMany(Ignored),
                .. repositories.SelectMany(inner => inner.Repository.OnlyLogged().Select(commit => $"{inner.Path}: commit {commit}, which only its log names"))],
            [.. found.Where(inner => !inner.IsRepository).Select(inner => inner.Path), .. repositories.Select(inner => $"{inner.Path}\n{inner.Repository.State()}")]);
    }

    private static (List<Inner> Found, List<string> Stored, string[] Going) All(string? worktree, string record)
    {
        var found = worktree == null ? [] : In(worktree, "").ToList();
        string[] going = worktree == null ? [record] : [worktree, SafeDeleteGit.Require(worktree, "rev-parse", "--show-toplevel"), record];
        var checkedOut = found.Where(inner => inner.IsRepository).Select(inner => Path.GetFullPath(SafeDeleteGit.Require(inner.Folder, "rev-parse", "--absolute-git-dir"))).ToList();
        var stored = checkedOut.Where(directory => going.Any(root => PathContainment.Within(directory, root))).Append(record)
            .SelectMany(directory => Stored(Path.Combine(directory, "modules"))).Distinct().Except(checkedOut).ToList();
        return (found, stored, going);
    }

    private static IEnumerable<string> Unlisted(DirectoryInfo folder, string path)
    {
        if (path.Length > 0 && Path.Exists(Path.Combine(folder.FullName, ".git")) && !IsRepository(folder.FullName))
            yield return path + ".git";
        foreach (var child in Children(folder).Where(child => !LinkSafeDelete.IsLink(child) && !child.Name.Equals(".git", PathContainment.Comparison)))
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

    private static IEnumerable<string> Ignored(Inner inner)
    {
        var build = new BuildOutput(inner.Folder);
        return ArchivePlan.IgnoredIn(inner.Folder).Where(entry => !build.Is(entry)).Select(entry => $"{inner.Path.TrimEnd('/')}/{entry}");
    }

    // QUIRK(Git): it lists an ignored folder without looking inside, and says nothing of what is in a submodule's.
    private static IEnumerable<Inner> In(string repository, string prefix)
    {
        var tracked = Listed(GitRunner.Run(repository, "ls-files", "--stage", "-z"), repository);
        foreach (var path in Submodules(repository, tracked))
        {
            var folder = new DirectoryInfo(Path.Combine(repository, path));
            if (!folder.Exists || !folder.EnumerateFileSystemInfos().Any())
                continue;
            var set = IsRepository(folder.FullName);
            yield return new Inner(prefix + path, folder.FullName, Submodule: true, set, HasWorktree: set);
            foreach (var found in set ? In(folder.FullName, $"{prefix}{path}/") : [])
                yield return found;
        }

        var folders = Listed(ArchivePlan.UntrackedIn(repository)).Concat(Listed(ArchivePlan.IgnoredTops(repository))).Where(path => path.EndsWith('/'));
        foreach (var path in folders.Union(TrackedFoldersWithAGitOfTheirOwn(repository, tracked), StringComparer.Ordinal))
            foreach (var found in Under(new DirectoryInfo(Path.Combine(repository, path)), prefix + path))
                yield return found;
    }

    private static IEnumerable<Inner> Under(DirectoryInfo folder, string path)
    {
        if (!folder.Exists)
            throw new InvalidDataException($"could not open the listed folder {path} to check for repositories");
        if (LinkSafeDelete.IsLink(folder))
            yield break;
        var repository = IsRepository(folder.FullName);
        var listed = repository && SafeDeleteGit.Read(folder.FullName, "rev-parse", "--show-cdup") is { Ok: true } up && up.Text.Trim().Length == 0
            && SafeDeleteGit.Read(folder.FullName, "rev-parse", "--is-inside-work-tree").Text.Trim() == "true";
        if (repository)
            yield return new Inner(path, folder.FullName, Submodule: false, IsRepository: true, HasWorktree: listed);
        foreach (var found in listed ? In(folder.FullName, path)
                     : Children(folder).Where(child => child.Name != ".git").SelectMany(child => Under(child, $"{path}{child.Name}/")))
            yield return found;
    }

    private static IEnumerable<DirectoryInfo> Children(DirectoryInfo folder)
    {
        HashSet<string>? decoded = null;
        foreach (var child in folder.EnumerateDirectories())
        {
            if (child.Name.Contains('\uFFFD') && (!Directory.Exists(child.FullName) || !(decoded ??= []).Add(child.Name)))
                throw new InvalidDataException($"a folder under {folder.FullName} has a name that is not valid UTF-8");
            yield return child;
        }
    }

    private static IEnumerable<string> Stored(string modules)
    {
        var folder = new DirectoryInfo(modules);
        if (!folder.Exists || LinkSafeDelete.IsLink(folder))
            yield break;
        foreach (var child in Children(folder))
        {
            var repository = IsRepository(child.FullName);
            if (repository)
                yield return child.FullName;
            foreach (var found in Stored(repository ? Path.Combine(child.FullName, "modules") : child.FullName))
                yield return found;
        }
    }

    private static string PathOf(string entry) => entry[(entry.IndexOf('\t') + 1)..];

    private static IEnumerable<string> Submodules(string repository, string[] tracked) =>
        tracked.Where(entry => entry.StartsWith("160000 ", StringComparison.Ordinal))
            .Select(PathOf).Where(path => ArchivePlan.LinkOnPath(repository, path) == null);

    private static IEnumerable<string> TrackedFoldersWithAGitOfTheirOwn(string repository, string[] tracked)
    {
        var folders = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in tracked.Select(PathOf))
            for (var end = path.LastIndexOf('/'); end > 0 && folders.Add(path[..(end + 1)]); end = path.LastIndexOf('/', end - 1))
            {
            }

        return folders.Where(folder => Path.Exists(Path.Combine(repository, folder, ".git")) && ArchivePlan.LinkOnPath(repository, folder) == null);
    }

    private static string[] Listed(GitResult result, string? trackedIn = null)
    {
        if (!result.Ok)
            throw new InvalidDataException($"git could not list its files: {result.ErrorLine}");
        if (!Utf8.IsValid(result.Output) && (trackedIn == null || !OnlyUnchangedFiles(trackedIn)))
            throw new InvalidDataException("git listed a path that is not valid UTF-8, so its contents cannot be checked. Give it a UTF-8 name first");
        return result.Entries;
    }

    // Git can check an ordinary file without .NET opening it by name. A filter or an index flag can hide edits.
    private static bool OnlyUnchangedFiles(string repository)
    {
        var listed = GitRunner.Run(repository, "-c", "core.fsmonitor=false", "ls-files", "--cached", "--modified", "-v", "--stage", "-z");
        if (!listed.Ok)
            return false;
        ReadOnlySpan<byte> entries = listed.Output;
        foreach (var range in entries.Split((byte)0))
        {
            var entry = entries[range];
            if (Utf8.IsValid(entry))
                continue;
            // Only H with a regular file mode is safe. A modified file has a second row starting with C.
            var parent = entry[..(entry.LastIndexOf((byte)'/') + 1)];
            if (!entry.StartsWith("H 100"u8) || !Utf8.IsValid(parent))
                return false;
        }
        var staged = GitRunner.Run(repository, "diff", "--cached", "--name-only", "--no-renames", "-z");
        var filtered = GitRunner.Run(repository, "ls-files", "-z", "--", ":(exclude,attr:!filter)", ":(exclude,attr:-filter)");
        return staged.Ok && Utf8.IsValid(staged.Output) && filtered.Ok && Utf8.IsValid(filtered.Output);
    }

    private static bool IsRepository(string folder)
    {
        var own = Path.Combine(folder, ".git");
        if (!Path.Exists(own) && !(File.Exists(Path.Combine(folder, "HEAD")) && Directory.Exists(Path.Combine(folder, "objects"))))
            return false;
        return SafeDeleteGit.Read(folder, "rev-parse", "--resolve-git-dir", Path.Exists(own) ? own : folder).Ok;
    }

    private sealed record Inner(string Path, string Folder, bool Submodule, bool IsRepository, bool HasWorktree);
}
