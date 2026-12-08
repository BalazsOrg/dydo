namespace DynaDocs.Services;

using System.Text.Json;
using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Serialization;
using DynaDocs.Utils;

/// <summary>
/// The user's time-limited opening of the protected tier (DR 075 §9). A lift opens one path, or the
/// whole tier, and expires on its own; nothing closes it. Each lift is one JSON line appended to the
/// record, which sits in the repository's git common dir, so a lift covers the main checkout and every
/// worktree; outside git it sits under dydo/_system/.local. A path is named from the root of the
/// checkout that holds it, so one line names the same file in every worktree. The folder holding any
/// repository's record is off-limits (<see cref="OffLimitsService"/>), so no agent can write, extend or
/// forge a lift. <see cref="IsLifted"/> is the one query: the protected tier asks it, and so does any
/// hook a lift governs, such as DR 075 §10's lint-config check, which may ask about a path outside the tier.
/// </summary>
public sealed partial class GuardLift
{
    public const string RecordFileName = "guard-lift.log";

    private readonly string _basePath;
    private readonly IConfigService _config;
    private readonly Func<string, bool> _offLimits;

    /// <param name="basePath">The directory a relative path is resolved against.</param>
    /// <param name="offLimits">Whether a full path is off-limits; the query never opens one.</param>
    private GuardLift(string recordFolder, string? gitCommonDir, string basePath, IConfigService config, Func<string, bool> offLimits)
    {
        RecordFolder = recordFolder;
        GitCommonDir = gitCommonDir;
        _basePath = basePath;
        _config = config;
        _offLimits = offLimits;
    }

    /// <summary>The folder that holds the record; agents may not touch it by any route.</summary>
    public string RecordFolder { get; }

    public string RecordPath => Path.Combine(RecordFolder, RecordFileName);

    /// <summary>The repository's git common dir, shared by every worktree; null outside git.</summary>
    public string? GitCommonDir { get; }

    /// <summary>
    /// The lift for the project at <paramref name="basePath"/>: its record in
    /// <c>&lt;git common dir&gt;/dydo/</c>, or, outside git, in <c>&lt;dydoRoot&gt;/_system/.local/guard-lift/</c>.
    /// </summary>
    public static GuardLift For(string basePath, IConfigService config, Func<string, bool> offLimits)
    {
        var common = FindCheckout(basePath)?.CommonDir;
        var folder = common != null
            ? Path.Combine(common, "dydo")
            : Path.Combine(config.GetDydoRoot(basePath), "_system", ".local", "guard-lift");
        return new GuardLift(Normalise(folder), common, basePath, config, offLimits);
    }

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
    /// files apart. An off-limits path is never open, and a record that cannot be read opens nothing.
    /// </summary>
    public bool IsLifted(string path, DateTimeOffset now)
    {
        var full = Resolve(path);
        if (_offLimits(full))
            return false;

        try
        {
            var lift = Of(full);
            var root = lift.ScopeRoot(full);
            var real = new Lazy<string>(() => RealPath(full));
            return lift.Entries().Any(entry => entry.HoldsAt(now) && (entry.Whole
                ? root != null
                : entry.Path != null && Located(entry.Path, root) is { } named && RealPath(named) == real.Value));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A checkout or folder the guard cannot read opens nothing; the guard's callers fail open.
            return false;
        }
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
    /// Whether <paramref name="path"/> is a lift record's folder or anything in it: this lift's, or
    /// the <c>dydo</c> folder of any git dir it passes through.
    /// </summary>
    public bool HoldsRecord(string path)
    {
        var full = Resolve(path);
        if (IsAtOrUnder(full, RecordFolder))
            return true;

        var segments = full.Split('/');
        return Enumerable.Range(1, segments.Length - 1).Any(at =>
            segments[at].Equals("dydo", StringComparison.OrdinalIgnoreCase) && IsGitDir(string.Join('/', segments[..at])));
    }

    /// <summary>
    /// Whether <paramref name="path"/> is a folder that holds a lift record's folder, a git dir: moving,
    /// copying into, deleting or re-permissioning it reaches the record too.
    /// </summary>
    public bool IsRecordContainer(string path)
    {
        var full = Resolve(path);
        return full.Equals(Path.GetDirectoryName(RecordFolder)!.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase) || IsGitDir(full);
    }

    /// <summary>
    /// Whether a word of a shell command names a lift record's folder: in its text, by this record's
    /// full path or last two segments (<c>.git/dydo</c>), or as a path read from <paramref name="directory"/>.
    /// </summary>
    public bool IsNamedBy(string word, string directory) =>
        IsNamedIn(word) || HoldsRecord(Path.IsPathRooted(word) ? word : Path.Combine(directory, word));

    /// <summary>
    /// Whether a text names the record's folder, by its full path or by its last two segments
    /// (<c>.git/dydo</c>), as any command may name a path, git's own included. Quotes and escapes are
    /// dropped and repeated or <c>./</c> separators collapsed first.
    /// </summary>
    public bool IsNamedIn(string text)
    {
        var plain = PathSeparatorNoiseRegex().Replace(ShellNoiseRegex().Replace(text.Replace('\\', '/'), ""), "/");
        var segments = RecordFolder.Split('/');
        return Names(plain, RecordFolder) || Names(plain, string.Join('/', segments[^2..]));
    }

    // needle as a whole path: not glued to a longer name on either side.
    private static bool Names(string text, string needle)
    {
        for (var at = text.IndexOf(needle, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = text.IndexOf(needle, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + needle.Length;
            if ((at == 0 || !IsNameCharacter(text[at - 1])) && (end == text.Length || !IsNameCharacter(text[end])))
                return true;
        }

        return false;
    }

    private static bool IsNameCharacter(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.';

    private static bool IsAtOrUnder(string path, string folder) =>
        path.Equals(folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);

    // A repository's git dir as git lays one out, a HEAD beside its objects.
    private static bool IsGitDir(string path) =>
        path.Length > 0 && File.Exists(Path.Combine(path, "HEAD")) && Directory.Exists(Path.Combine(path, "objects"));

    // The folder this lift names a path in from: the path's checkout in this repository, or, for a
    // lift outside git, this project. Null for a path elsewhere, which only its full path names.
    private string? ScopeRoot(string full)
    {
        if (GitCommonDir != null)
            return FindCheckout(Path.GetDirectoryName(full) ?? full) is { } checkout && checkout.CommonDir == GitCommonDir ? checkout.Root : null;

        var project = Normalise(_config.GetProjectRoot(_basePath) ?? _basePath);
        return IsAtOrUnder(full, project) ? project : null;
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
        try
        {
            return File.Exists(RecordPath) ? File.ReadLines(RecordPath).Select(Parse).OfType<GuardLiftEntry>().ToList() : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A record the guard cannot read opens nothing: the protected tier stays closed.
            return [];
        }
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

    [GeneratedRegex(@"[""'`^]")]
    private static partial Regex ShellNoiseRegex();

    [GeneratedRegex(@"/(?:\./|/)+")]
    private static partial Regex PathSeparatorNoiseRegex();
}
