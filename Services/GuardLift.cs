namespace DynaDocs.Services;

using System.Text.Json;
using DynaDocs.Models;
using DynaDocs.Serialization;
using DynaDocs.Utils;

/// <summary>
/// The user's time-limited opening of the protected tier (DR 075 §9). A lift opens one path, or the
/// whole tier, and expires on its own; nothing closes it. Each lift is one JSON line appended to the
/// record, which sits in the repository's git common dir, so a lift covers the main checkout and every
/// worktree; outside git it sits under dydo/_system/.local. A path is named from the root of the
/// checkout that holds it, so one line names the same file in every worktree. The lift changes no tier:
/// the tiers match a path as they always have, and <see cref="IsLifted"/>, the one query, answers only
/// whether a lift opens it. The protected tier asks it, and so does any hook a lift governs, such as
/// DR 075 §10's lint-config check, which may ask about a path outside the tier. The folder holding any
/// repository's record is off-limits (<see cref="IsRecord"/>), so no agent can write, extend or forge a lift.
/// </summary>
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

    /// <summary>
    /// The lift of the project at <paramref name="basePath"/>, which a relative path is read from.
    /// <paramref name="offLimits"/> is the off-limits tier of the project asking, as it matches a path
    /// named from the root of the checkout holding it, or, outside git, a full path; no lift opens a
    /// path it holds. Nothing is read until the lift is asked.
    /// </summary>
    public static GuardLift For(string basePath, IConfigService config, Func<string, bool> offLimits) =>
        new(basePath, config, offLimits);

    /// <summary>The repository's git common dir, shared by every worktree; null outside git.</summary>
    public string? GitCommonDir => FindCheckout(_basePath)?.CommonDir;

    /// <summary>
    /// The folder that holds the record: <c>&lt;git common dir&gt;/dydo/</c>, or, outside git,
    /// <c>dydo/_system/.local/guard-lift/</c> under the project root, whatever <c>structure.root</c>
    /// names, where the built-in off-limits tier holds it.
    /// </summary>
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

    /// <summary>
    /// Whether a lift holding at <paramref name="now"/> opens <paramref name="path"/>. The lift asked is
    /// that of the repository holding the path. A whole lift opens every path in its repository's
    /// checkouts (outside git, its project), a path lift its one file, matched as the filesystem tells
    /// files apart. No off-limits path opens (<see cref="IsOffLimits"/>), and what cannot be read opens nothing.
    /// </summary>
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
            // A checkout, policy or record the query cannot read opens nothing. The guard fails open on
            // a fault, so the protected tier must stay closed here.
            return false;
        }
    }

    /// <summary>
    /// Whether no lift ever opens <paramref name="path"/>: it is in a lift record's folder, or, named
    /// from the root of the checkout that holds it, it sits in that checkout's dydo/_system or is
    /// off-limits to the project asking or under that checkout's files-off-limits.md, or, named from
    /// the root of a checkout enclosing that one, it is under the enclosing checkout's
    /// files-off-limits.md. A worktree nested in the main checkout's dydo/_system/.local/worktrees is
    /// a checkout of its own, so the outer dydo/_system does not hold its files; the outer
    /// files-off-limits.md rules still judge them, named from the outer root. A path outside git is
    /// judged by the project asking.
    /// </summary>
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

    // Whether the files-off-limits.md of the checkout at root rules out named, a path from that root,
    // by its own rules and whitelist alone. The built-in dydo/_system rule holds only the checkout's
    // own files, so a worktree nested in its dydo/_system/.local/worktrees meets only these rules.
    private bool RuledOffLimits(string root, string named)
    {
        var tiers = new OffLimitsService(_config);
        tiers.LoadPatterns(root);
        var path = PathUtils.NormalizeForPattern(named);
        return !tiers.WhitelistPatterns.Any(pattern => Matches(path, pattern)) && tiers.Patterns.Any(pattern => Matches(path, pattern));
    }

    // A files-off-limits.md rule matches as the off-limits tier matches it: the whole path, or the
    // file name alone when the rule names no folder.
    private static bool Matches(string path, string pattern) =>
        GlobMatcher.CompileGlob(pattern).IsMatch(path)
        || (!pattern.Contains('/') && !pattern.Contains("**") && GlobMatcher.CompileGlob(pattern).IsMatch(Path.GetFileName(path)));

    // The roots of the checkouts enclosing the one at root, nearest first.
    private static IEnumerable<string> EnclosingRoots(string root)
    {
        while (Path.GetDirectoryName(root) is { } parent && FindCheckout(parent) is { } outer)
            yield return root = outer.Root;
    }

    /// <summary>
    /// Appends a lift of <paramref name="path"/>, or of the whole tier when it is null, holding
    /// <paramref name="minutes"/> from <paramref name="now"/>. The path is named from its checkout's
    /// root when it sits in this repository (outside git, in this project), else absolutely.
    /// </summary>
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

    // A repository's git dir as git lays one out, a HEAD beside its objects.
    private static bool IsGitDir(string path) =>
        path.Length > 0 && File.Exists(Path.Combine(path, "HEAD")) && Directory.Exists(Path.Combine(path, "objects"));

    // The folder this lift names a path in from: the path's checkout in this repository, or, for a
    // lift outside git, this project. Null for a path elsewhere, which only its full path names.
    private string? ScopeRoot(string full)
    {
        if (GitCommonDir is { } common)
            return FindCheckout(Path.GetDirectoryName(full) ?? full) is { } checkout && checkout.CommonDir == common ? checkout.Root : null;

        // As the filesystem tells folders apart: on Linux App and app are two projects. Only a spelling
        // that differs by case alone asks the filesystem, which lists each folder on the way.
        var project = Normalise(_config.GetProjectRoot(_basePath) ?? _basePath);
        var within = IsAtOrUnder(full, project, StringComparison.Ordinal)
            || (IsAtOrUnder(full, project) && IsAtOrUnder(RealPath(full), RealPath(project), StringComparison.Ordinal));
        return within ? project : null;
    }

    private string Key(string full) =>
        ScopeRoot(full) is { } root ? Path.GetRelativePath(root, full).Replace('\\', '/') : full;

    // A record line's path as a full path: from the scope root, when it names one relatively.
    private static string? Located(string key, string? root)
    {
        if (Path.IsPathRooted(key))
            return key;
        return root == null ? null : Normalise(Path.Combine(root, key));
    }

    /// <summary>
    /// <paramref name="full"/> as the filesystem spells it: each segment that exists by its name on
    /// disk. Two spellings are one file exactly when their real paths are equal: on Linux dydo.json and
    /// DYDO.JSON are two files, on Windows one.
    /// </summary>
    private static string RealPath(string full)
    {
        var root = Path.GetPathRoot(full) ?? "";
        // A drive letter or share reads in any case on Windows; "/" has none.
        var real = root.ToUpperInvariant();
        foreach (var segment in full[root.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries))
            real = Path.Combine(real, OnDiskName(real, segment));
        return real.Replace('\\', '/');
    }

    // The entry the filesystem opens for name in directory, by its own spelling; name when there is
    // none, or when name is that spelling.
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

    // Read on every query, so a lift the user appends meanwhile is seen at once.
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

    /// <summary>
    /// The git common dir of the repository holding <paramref name="start"/>. Null outside git.
    /// </summary>
    internal static string? FindGitCommonDir(string start) => FindCheckout(start)?.CommonDir;

    /// <summary>
    /// The checkout holding <paramref name="start"/>, read as git lays it out: its root, the nearest
    /// folder with a <c>.git</c> directory, or with a <c>.git</c> file whose <c>gitdir:</c> names one,
    /// and its git common dir, the directory that git dir's <c>commondir</c> file names, when it has
    /// one. As in git, a <c>.git</c> without a <c>HEAD</c> is no repository and the walk goes on. Null
    /// outside git. No process is started: the guard asks on every call.
    /// </summary>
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
