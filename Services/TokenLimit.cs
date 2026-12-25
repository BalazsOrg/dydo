namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// The file token limit of DR 069: every file, tests included, holds at most <see cref="Tokens"/>
/// tokens, counted as bytes ÷ 4. Its ignore file skips files nobody writes by hand (path a): each
/// entry is an exact path from the project root, or a generated-directory glob ending in
/// <c>/**</c>, under its own <c>#</c> reason line, which holds text. A blank line ends a reason. The gate in
/// <c>dydo pr-ready</c> and the guard's edit-time nudge both read it from here.
/// </summary>
internal sealed class TokenLimit
{
    private readonly List<string> _entries = [];

    private TokenLimit(string projectRoot, TokenLimitConfig? config)
    {
        ProjectRoot = projectRoot;
        Tokens = config?.Tokens is > 0 and var tokens ? tokens : TokenLimitConfig.DefaultTokens;
        IgnoreFile = PathUtils.NormalizePath(config?.IgnoreFile ?? TokenLimitConfig.DefaultIgnoreFile);
        ReadIgnoreFile();
    }

    public string ProjectRoot { get; }

    public int Tokens { get; }

    /// <summary>The ignore file's forward-slash path from the project root.</summary>
    public string IgnoreFile { get; }

    /// <summary>Every reason the ignore file is wrong: an entry without a reason, of another shape, or matching no file.</summary>
    public List<string> Problems { get; } = [];

    public List<string> Warnings { get; } = [];

    public static TokenLimit Load(string projectRoot, DydoConfig? config) => new(projectRoot, config?.TokenLimit);

    /// <summary>Bytes ÷ 4, rounded up, so a file one byte past the limit reads as past it.</summary>
    public static long Count(long bytes) => (bytes + 3) / 4;

    public bool IsOver(long bytes) => bytes > Tokens * 4L;

    /// <summary>Whether an entry covers <paramref name="relative"/>, a forward-slash path from the project root.</summary>
    public bool Ignores(string relative) => _entries.Any(entry => entry.EndsWith("/**", StringComparison.Ordinal)
        ? relative.StartsWith(entry[..^2], StringComparison.Ordinal)
        : relative == entry);

    private void ReadIgnoreFile()
    {
        var path = Path.Combine(ProjectRoot, IgnoreFile);
        if (!File.Exists(path))
            return;

        var reason = false;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0) { reason = false; continue; }
            // A reason is text: a bare '#' gives none.
            if (line.StartsWith('#')) { reason = line.TrimStart('#').Trim().Length > 0; continue; }

            if (!reason)
                Problems.Add($"{IgnoreFile} entry has no reason line: {line}");
            else if (!IsEntryShape(line))
                Problems.Add($"{IgnoreFile} entry is neither an exact path nor a directory glob ending in /**: {line}");
            else if (!MatchesAFile(line))
                Problems.Add($"{IgnoreFile} entry matches no file: {line}");
            else
                _entries.Add(line);
            reason = false;
        }
    }

    private static bool IsEntryShape(string entry)
    {
        var path = entry.EndsWith("/**", StringComparison.Ordinal) ? entry[..^3] : entry;
        return path.Length > 0
            && path.IndexOfAny(['*', '?', '[', '\\']) < 0
            && !Path.IsPathRooted(path)
            && path.Split('/').All(segment => segment is not ("" or "." or ".."));
    }

    private bool MatchesAFile(string entry)
    {
        if (!entry.EndsWith("/**", StringComparison.Ordinal))
            return File.Exists(Path.Combine(ProjectRoot, entry));
        var directory = Path.Combine(ProjectRoot, entry[..^3]);
        return Directory.Exists(directory) && Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Any();
    }
}
