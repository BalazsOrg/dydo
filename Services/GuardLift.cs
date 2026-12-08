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
/// worktree; outside git it sits under dydo/_system/.local. The folder holding the record is off-limits
/// (<see cref="OffLimitsService"/>), so no agent can write, extend or forge a lift.
/// <see cref="IsLifted"/> is the one query: the protected tier asks it, and so does any hook a lift
/// governs, such as DR 075 §10's lint-config check, which may ask about a path outside the tier.
/// </summary>
public sealed partial class GuardLift
{
    public const string RecordFileName = "guard-lift.log";

    private readonly string _basePath;
    private readonly Func<string, string> _key;
    private List<GuardLiftEntry>? _entries;

    /// <param name="basePath">The directory a relative path is resolved against when it may name the record.</param>
    /// <param name="key">A path in the protected tier's normalised form, so a lift matches what the tier matches.</param>
    private GuardLift(string recordFolder, string? gitCommonDir, string basePath, Func<string, string> key)
    {
        RecordFolder = recordFolder;
        GitCommonDir = gitCommonDir;
        _basePath = basePath;
        _key = key;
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
    public static GuardLift For(string basePath, Func<string> dydoRoot, Func<string, string> key)
    {
        var common = FindGitCommonDir(basePath);
        var folder = common != null
            ? Path.Combine(common, "dydo")
            : Path.Combine(dydoRoot(), "_system", ".local", "guard-lift");
        return new GuardLift(Normalise(folder), common == null ? null : Normalise(common), basePath, key);
    }

    /// <summary>
    /// Whether a lift holding at <paramref name="now"/> opens <paramref name="path"/>: a whole lift
    /// opens every path it is asked about, a path lift only its own. A record that cannot be read opens nothing.
    /// </summary>
    public bool IsLifted(string path, DateTimeOffset now)
    {
        var key = _key(path);
        return Entries().Any(entry => entry.HoldsAt(now)
            && (entry.Whole || string.Equals(entry.Path, key, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Appends a lift of <paramref name="path"/>, or of the whole tier when it is null, holding
    /// <paramref name="minutes"/> from <paramref name="now"/>.
    /// </summary>
    public GuardLiftEntry Open(string? path, int minutes, DateTimeOffset now, string cwd)
    {
        var entry = new GuardLiftEntry
        {
            Lifted = now.UtcDateTime,
            Expires = now.AddMinutes(minutes).UtcDateTime,
            Path = path == null ? null : _key(path),
            Whole = path == null,
            Cwd = cwd,
        };
        Directory.CreateDirectory(RecordFolder);
        File.AppendAllText(RecordPath, JsonSerializer.Serialize(entry, GuardLiftJsonContext.Default.GuardLiftEntry) + "\n");
        _entries = null;
        return entry;
    }

    /// <summary>Whether <paramref name="path"/> is the record's folder or anything in it.</summary>
    public bool HoldsRecord(string path)
    {
        var full = Resolve(path);
        return full.Equals(RecordFolder, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(RecordFolder + "/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether <paramref name="path"/> is the folder that contains the record's folder, the git common
    /// dir: moving, copying into, deleting or re-permissioning it reaches the record too.
    /// </summary>
    public bool IsRecordContainer(string path) =>
        Resolve(path).Equals(Path.GetDirectoryName(RecordFolder)!.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a shell command's text names the record's folder, by its full path or by its last two
    /// segments (<c>.git/dydo</c>), as any command may name a path, git's own included. Quotes and
    /// escapes are dropped and repeated or <c>./</c> separators collapsed first.
    /// </summary>
    public bool IsNamedIn(string command)
    {
        var text = PathSeparatorNoiseRegex().Replace(ShellNoiseRegex().Replace(command.Replace('\\', '/'), ""), "/");
        var segments = RecordFolder.Split('/');
        return Names(text, RecordFolder) || Names(text, string.Join('/', segments[^2..]));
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

    private string Resolve(string path) =>
        PathUtils.CollapseRelativeSegments(Path.IsPathRooted(path) ? path : Path.Combine(_basePath, path));

    private static string Normalise(string path) => PathUtils.CollapseRelativeSegments(path);

    private List<GuardLiftEntry> Entries()
    {
        if (_entries != null)
            return _entries;

        try
        {
            _entries = File.Exists(RecordPath) ? File.ReadLines(RecordPath).Select(Parse).OfType<GuardLiftEntry>().ToList() : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A record the guard cannot read opens nothing: the protected tier stays closed.
            _entries = [];
        }

        return _entries;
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
    /// The git common dir of the repository holding <paramref name="start"/>, read as git lays it out:
    /// the nearest <c>.git</c> directory, or the directory a <c>.git</c> file's <c>gitdir:</c> names,
    /// and then the directory that one's <c>commondir</c> file names, when it has one. As in git, a
    /// <c>.git</c> without a <c>HEAD</c> is no repository and the walk goes on. Null outside git.
    /// No process is started: the guard asks on every call.
    /// </summary>
    internal static string? FindGitCommonDir(string start)
    {
        for (var directory = new DirectoryInfo(Path.GetFullPath(start)); directory != null; directory = directory.Parent)
        {
            var dotGit = Path.Combine(directory.FullName, ".git");
            var gitDir = File.Exists(dotGit) ? GitDirNamedBy(dotGit) : dotGit;
            if (gitDir == null || !File.Exists(Path.Combine(gitDir, "HEAD")))
                continue;

            var commonDir = Path.Combine(gitDir, "commondir");
            return File.Exists(commonDir) ? Path.GetFullPath(File.ReadAllText(commonDir).Trim(), gitDir) : gitDir;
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
