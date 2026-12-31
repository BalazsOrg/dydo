namespace DynaDocs.Services;

internal sealed record ArchivePlan(
    IReadOnlyList<string> Tracked,
    IReadOnlyList<string> Untracked,
    IReadOnlyList<string> Evidence,
    IReadOnlyList<string> Ignored,
    IReadOnlyList<ArchiveLink> Links,
    IReadOnlyList<string> LeftOut,
    int SkippedBuildOutput,
    IReadOnlyList<string> BuildFolders)
{
    public bool IsEmpty => Tracked.Count + Untracked.Count + Evidence.Count + Ignored.Count + Links.Count == 0;

    public bool Matches(ArchivePlan other) => Tracked.SequenceEqual(other.Tracked) && Untracked.SequenceEqual(other.Untracked)
        && Evidence.SequenceEqual(other.Evidence) && Ignored.SequenceEqual(other.Ignored) && Links.SequenceEqual(other.Links) && LeftOut.SequenceEqual(other.LeftOut);

    public static ArchivePlan Collect(string worktree, IReadOnlyList<string> tracked, IReadOnlyList<string> dydoRoots)
    {
        var untracked = UntrackedIn(worktree);
        var evidence = GitRunner.Run(worktree, ["ls-files", "--others", "--ignored", "--exclude-standard", "-z",
            "--", .. dydoRoots.Select(AgentsFolder)]);
        var failed = new[] { untracked, evidence }.FirstOrDefault(result => !result.Ok);
        if (failed != null)
            throw new InvalidDataException($"git could not list its changes: {failed.Error}");

        var links = new List<ArchiveLink>();
        var newPaths = untracked.Entries.Distinct(StringComparer.Ordinal).ToLookup(path => path.EndsWith('/'));
        var build = new BuildOutput(worktree);
        var made = evidence.Entries.ToLookup(path => dydoRoots.Select(AgentsFolder).Where(agents => path.StartsWith(agents, StringComparison.OrdinalIgnoreCase))
            .Select(agents => build.Around(path, agents.Length)).FirstOrDefault(folder => folder != null));
        var kept = made[null].ToArray();
        var ignored = IgnoredIn(worktree).Where(path => !dydoRoots.Any(root => path.StartsWith(AgentsFolder(root), StringComparison.Ordinal))).ToLookup(build.Is);
        var others = ignored[false].ToLookup(path => !path.EndsWith('/') && LinkOnPath(worktree, path) == null);
        return new ArchivePlan(
            tracked,
            WithoutLinks(worktree, [.. newPaths[false]], links),
            WithoutLinks(worktree, kept, links),
            [.. others[true]],
            links,
            [.. newPaths[true], .. others[false]],
            evidence.Entries.Length - kept.Length,
            [.. ignored[true], .. made.Select(folder => folder.Key).OfType<string>()]);
    }

    // QUIRK(Git): only --killed shows a clone replacing a tracked file. It can list a file replacing a folder twice.
    internal static GitResult UntrackedIn(string worktree) =>
        GitRunner.Run(worktree, "ls-files", "--others", "--exclude-standard", "--killed", "-z");

    // QUIRK(Git): --directory omits an ignored folder in place of a tracked file unless --killed is also given.
    internal static GitResult IgnoredTops(string worktree) =>
        GitRunner.Run(worktree, "ls-files", "--others", "--ignored", "--exclude-standard", "--directory", "--killed", "-z");

    internal static List<string> IgnoredIn(string worktree)
    {
        var tops = IgnoredTops(worktree);
        if (!tops.Ok)
            throw new InvalidDataException($"git could not list its changes: {tops.ErrorLine}");
        var entries = tops.Entries.Distinct(StringComparer.Ordinal).ToList();
        var holders = entries.SelectMany(Above).ToHashSet(StringComparer.Ordinal);
        return [.. entries.Where(path => !holders.Contains(path))];
    }

    private static IEnumerable<string> Above(string path)
    {
        for (var end = path.TrimEnd('/').LastIndexOf('/'); end > 0; end = path.LastIndexOf('/', end - 1))
            yield return path[..(end + 1)];
    }

    public static IReadOnlyList<string>? EvidenceRoots(string worktree, string? head, out string? reason)
    {
        var configured = ConfiguredRoots(worktree, head, out reason);
        if (reason != null)
            return null;
        var roots = new List<string?> { GitSpelling(worktree, ConfigService.DefaultRoot) };
        roots.AddRange(configured.Where(root => root.Length > 0).Select(root => GitSpelling(worktree, root)));

        return [.. roots.OfType<string>().Distinct(StringComparer.Ordinal)];
    }

    internal static string? GitSpelling(string worktree, string root)
    {
        var top = Path.GetFullPath(worktree);
        var full = Path.GetFullPath(Path.Combine(top, root.Replace('\\', '/')));
        var relative = Path.GetRelativePath(top, full).Replace('\\', '/').Trim('/');
        if (relative == ".")
            return "";
        var outside = relative == ".." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative);
        return outside ? null : relative;
    }

    private static string AgentsFolder(string root) => root.Length == 0 ? "agents/" : $"{root}/agents/";

    private static List<string> ConfiguredRoots(string worktree, string? head, out string? reason)
    {
        reason = null;
        var roots = new List<string>();
        var name = ConfigService.ConfigFileName;
        var atHead = head == null ? null : ReadAt(worktree, head, name);
        if (atHead is { Ok: false })
        {
            reason = $"git could not read {name} at HEAD ({atHead.Error}), so the evidence folders to archive are unknown";
            return roots;
        }

        var source = $"{name} at HEAD";
        try
        {
            if (atHead != null)
                roots.Add(ConfigService.Parse(ConfigService.Decode(atHead.Output)).Structure.Root);
            source = $"the working tree's {name}";
            var path = Path.Combine(worktree, name);
            if (File.Exists(path))
                roots.Add(ConfigService.ReadFile(path).Structure.Root);
        }
        catch (InvalidDataException ex)
        {
            reason = $"{source} cannot be parsed ({ex.Message}), so the evidence folders to archive are unknown";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            reason = $"{source} could not be read ({ex.Message}), so the evidence folders to archive are unknown";
        }

        return roots;
    }

    private static GitResult? ReadAt(string worktree, string commit, string name)
    {
        var listed = GitRunner.Run(worktree, "ls-tree", "-z", commit, "--", name);
        if (!listed.Ok)
            return listed;
        return listed.Output.Length == 0 ? null : GitRunner.Run(worktree, "show", $"{commit}:{name}");
    }

    private static List<string> WithoutLinks(string worktree, string[] paths, List<ArchiveLink> links)
    {
        var kept = new List<string>();
        foreach (var path in paths)
        {
            var link = LinkOnPath(worktree, path);
            if (link == null)
                kept.Add(path);
            else if (links.All(known => known.Path != link.Path))
                links.Add(link);
        }

        return kept;
    }

    internal static ArchiveLink? LinkOnPath(string worktree, string relativePath)
    {
        var current = worktree;
        var walked = new List<string>();
        foreach (var segment in relativePath.TrimEnd('/').Split('/'))
        {
            current = Path.Combine(current, segment);
            walked.Add(segment);
            // QUIRK(.NET): a missing path reports every attribute bit, so it looks like a link.
            var info = new FileInfo(LinkSafeDelete.Extended(current));
            if ((int)info.Attributes != -1 && LinkSafeDelete.IsLink(info))
                return new ArchiveLink(string.Join('/', walked),
                    info.Attributes.HasFlag(FileAttributes.Directory) ? "directory" : "file",
                    info.LinkTarget ?? "(unreadable)");
        }

        return null;
    }
}
