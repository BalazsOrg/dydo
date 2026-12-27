namespace DynaDocs.Services;

using System.Text.Json;
using DynaDocs.Models;
using DynaDocs.Serialization;
using DynaDocs.Utils;

public sealed class GuardLift
{
    public const string RecordFileName = "guard-lift.log";

    /// <summary>The off-limits pattern a lift record's folder answers to: the dydo folder of any git dir.</summary>
    public const string RecordPattern = "<git dir>/dydo/**";

    private readonly string _basePath;
    private readonly IConfigService _config;
    private readonly Func<string, bool> _offLimits;

    private GuardLift(string basePath, IConfigService config, Func<string, bool> offLimits)
    {
        _basePath = basePath;
        _config = config;
        _offLimits = offLimits;
    }

    public static GuardLift For(string basePath, IConfigService config, Func<string, bool> offLimits) =>
        new(basePath, config, offLimits);

    /// <summary>The repository's git common dir, shared by every worktree; null outside git.</summary>
    public string? GitCommonDir => FindCheckout(_basePath)?.CommonDir;

    public string RecordFolder => Normalise(GitCommonDir is { } common
        ? Path.Combine(common, "dydo")
        : Path.Combine(_config.GetProjectRoot(_basePath) ?? _basePath, "dydo", "_system", ".local", "guard-lift"));

    public string RecordPath => Path.Combine(RecordFolder, RecordFileName);

    /// <summary>
    /// The lift of the repository that holds <paramref name="path"/>: this one, or the one whose record
    /// sits in that repository's git common dir. A path outside git keeps this lift.
    /// </summary>
    public GuardLift Of(string path)
    {
        var checkout = FindCheckout(Path.GetDirectoryName(Resolve(path)) ?? _basePath);
        return checkout == null || checkout.Value.CommonDir == GitCommonDir ? this : For(checkout.Value.Root, _config, _offLimits);
    }

    public bool IsLifted(string path, DateTimeOffset now)
    {
        try
        {
            var full = Resolve(path);
            var lift = Of(full);
            var holding = lift.Entries().Where(entry => entry.HoldsAt(now)).ToList();
            if (holding.Count == 0 || IsOffLimits(full))
                return false;

            var root = lift.ScopeRoot(full);
            var real = new Lazy<string>(() => RealPath(full));
            return holding.Any(entry => entry.Whole
                ? root != null
                : entry.Path != null && Located(entry.Path, root) is { } named && RealPath(named) == real.Value);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool IsOffLimits(string path)
    {
        var full = Resolve(path);
        if (IsRecord(full))
            return true;
        if (FindCheckout(Path.GetDirectoryName(full) ?? full) is not { } checkout)
            return _offLimits(full);

        var named = NamedFrom(checkout.Root, full);
        return IsAtOrUnder(named, "dydo/_system") || _offLimits(named)
            || EnclosingRoots(checkout.Root).Prepend(checkout.Root).Any(root => RuledOffLimits(root, NamedFrom(root, full)));
    }

    private static string NamedFrom(string root, string full) => Path.GetRelativePath(root, full).Replace('\\', '/');

    private bool RuledOffLimits(string root, string named)
    {
        var tiers = new OffLimitsService(_config);
        tiers.LoadPatterns(root);
        var path = PathUtils.NormalizeForPattern(named);
        return !tiers.WhitelistPatterns.Any(pattern => Matches(path, pattern)) && tiers.Patterns.Any(pattern => Matches(path, pattern));
    }

    private static bool Matches(string path, string pattern) =>
        GlobMatcher.CompileGlob(pattern).IsMatch(path)
        || (!pattern.Contains('/') && !pattern.Contains("**") && GlobMatcher.CompileGlob(pattern).IsMatch(Path.GetFileName(path)));

    private static IEnumerable<string> EnclosingRoots(string root)
    {
        while (Path.GetDirectoryName(root) is { } parent && FindCheckout(parent) is { } outer)
            yield return root = outer.Root;
    }

    public GuardLiftEntry Open(string? path, int minutes, DateTimeOffset now, string cwd)
    {
        var entry = new GuardLiftEntry
        {
            Lifted = now.UtcDateTime,
            Expires = now.AddMinutes(minutes).UtcDateTime,
            Path = path == null ? null : Key(Resolve(path)),
            Whole = path == null,
            Cwd = cwd,
        };
        Directory.CreateDirectory(RecordFolder);
        File.AppendAllText(RecordPath, JsonSerializer.Serialize(entry, GuardLiftJsonContext.Default.GuardLiftEntry) + "\n");
        return entry;
    }

    /// <summary>
    /// Whether the full path <paramref name="full"/> is a lift record's folder or anything in it: the
    /// <c>dydo</c> folder of any git dir, by path shape, whether or not a record exists there yet.
    /// </summary>
    public static bool IsRecord(string full)
    {
        var segments = full.Replace('\\', '/').Split('/');
        return Enumerable.Range(1, segments.Length - 1).Any(at =>
            segments[at].Equals("dydo", StringComparison.OrdinalIgnoreCase) && IsGitDir(string.Join('/', segments[..at])));
    }

    /// <summary>
    /// Whether the full path <paramref name="full"/> is a git dir, the folder that holds a lift record's
    /// folder: a copy, link or move into it can put a forged one there.
    /// </summary>
    public static bool IsRecordContainer(string full) => IsGitDir(full);

    private static bool IsAtOrUnder(string path, string folder, StringComparison comparison = StringComparison.OrdinalIgnoreCase) =>
        path.Equals(folder, comparison) || path.StartsWith(folder + "/", comparison);

    private static bool IsGitDir(string path) =>
        path.Length > 0 && File.Exists(Path.Combine(path, "HEAD")) && Directory.Exists(Path.Combine(path, "objects"));

    private string? ScopeRoot(string full)
    {
        if (GitCommonDir is { } common)
            return FindCheckout(Path.GetDirectoryName(full) ?? full) is { } checkout && checkout.CommonDir == common ? checkout.Root : null;

        var project = Normalise(_config.GetProjectRoot(_basePath) ?? _basePath);
        var within = IsAtOrUnder(full, project, StringComparison.Ordinal)
            || (IsAtOrUnder(full, project) && IsAtOrUnder(RealPath(full), RealPath(project), StringComparison.Ordinal));
        return within ? project : null;
    }

    private string Key(string full) =>
        ScopeRoot(full) is { } root ? Path.GetRelativePath(root, full).Replace('\\', '/') : full;

    private static string? Located(string key, string? root)
    {
        if (Path.IsPathRooted(key))
            return key;
        return root == null ? null : Normalise(Path.Combine(root, key));
    }

    private static string RealPath(string full)
    {
        var root = Path.GetPathRoot(full) ?? "";
        var real = root.ToUpperInvariant();
        foreach (var segment in full[root.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries))
            real = Path.Combine(real, OnDiskName(real, segment));
        return real.Replace('\\', '/');
    }

    private static string OnDiskName(string directory, string name)
    {
        if (name.IndexOfAny(['*', '?']) >= 0 || !Path.Exists(Path.Combine(directory, name)))
            return name;

        var spellings = Directory.EnumerateFileSystemEntries(directory, name, new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive })
            .Select(Path.GetFileName).ToList();
        return spellings.Contains(name, StringComparer.Ordinal) ? name : spellings.FirstOrDefault() ?? name;
    }

    private string Resolve(string path) =>
        Normalise(Path.IsPathRooted(path) ? path : Path.Combine(_basePath, path));

    private static string Normalise(string path) => PathUtils.CollapseRelativeSegments(path);

    private List<GuardLiftEntry> Entries()
    {
        var record = RecordPath;
        return File.Exists(record) ? File.ReadLines(record).Select(Parse).OfType<GuardLiftEntry>().ToList() : [];
    }

    private static GuardLiftEntry? Parse(string line)
    {
        try
        {
            return string.IsNullOrWhiteSpace(line) ? null : JsonSerializer.Deserialize(line, GuardLiftJsonContext.Default.GuardLiftEntry);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string? FindGitCommonDir(string start) => FindCheckout(start)?.CommonDir;

    internal static (string Root, string CommonDir)? FindCheckout(string start)
    {
        for (var directory = new DirectoryInfo(Path.GetFullPath(start)); directory != null; directory = directory.Parent)
        {
            var dotGit = Path.Combine(directory.FullName, ".git");
            var gitDir = File.Exists(dotGit) ? GitDirNamedBy(dotGit) : dotGit;
            if (gitDir == null || !File.Exists(Path.Combine(gitDir, "HEAD")))
                continue;

            var commonDir = Path.Combine(gitDir, "commondir");
            var common = File.Exists(commonDir) ? Path.GetFullPath(File.ReadAllText(commonDir).Trim(), gitDir) : gitDir;
            return (Normalise(directory.FullName), Normalise(common));
        }

        return null;
    }

    private static string? GitDirNamedBy(string dotGitFile)
    {
        const string prefix = "gitdir:";
        var line = File.ReadLines(dotGitFile).FirstOrDefault()?.Trim();
        return line != null && line.StartsWith(prefix, StringComparison.Ordinal)
            ? Path.GetFullPath(line[prefix.Length..].Trim(), Path.GetDirectoryName(dotGitFile)!)
            : null;
    }
}
