namespace DynaDocs.Utils;

/// <summary>
/// Whether one filesystem path is, or lies inside, another.
/// <para>
/// <see cref="Same"/> and <see cref="Within"/> compare by the platform default,
/// <see cref="Comparison"/>: ignore case on Windows, exact elsewhere. Safe-delete uses them.
/// </para>
/// <para>
/// <see cref="ScopeWithin"/> and <see cref="ScopeSame"/> are how check and fix select docs for a
/// path the user named. Each keeps the case-insensitive match check and fix used before
/// (<see cref="ScopeWithin"/>: <see cref="string.ToLowerInvariant()"/> per segment, as directory
/// scopes did; <see cref="ScopeSame"/>: <see cref="StringComparison.OrdinalIgnoreCase"/>, as
/// single-file selection did), so an alternate spelling on a case-folding volume still names its
/// place, except that two names one directory lists side by side are two places
/// (<c>docs/guides</c> and <c>docs/Guides</c> on Linux). Where the directory cannot be listed,
/// the names match.
/// </para>
/// </summary>
internal static class PathContainment
{
    internal static StringComparison Comparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    internal static bool Same(string a, string b) =>
        string.Equals(Full(a), Full(b), Comparison);

    internal static bool Within(string path, string root)
    {
        // A volume root such as "/" or "C:\" already ends in its separator; never double it.
        var parent = Path.GetFullPath(root);
        if (!Path.EndsInDirectorySeparator(parent)) parent += Path.DirectorySeparatorChar;
        return Same(path, root) || Path.GetFullPath(path).StartsWith(parent, Comparison);
    }

    /// <summary>
    /// <paramref name="path"/>, from <paramref name="from"/> when it is relative, as the system walks it: name by name, every link
    /// followed, and <c>..</c> the parent of where that has led. Not all of it has to exist. Throws on a loop.
    /// </summary>
    internal static string Real(string path, string? from = null)
    {
        var whole = from == null ? Path.GetFullPath(path) : Path.Combine(from, path);
        var current = Path.GetPathRoot(whole)!;
        var ahead = new Stack<string>(Names(whole).Reverse());
        for (var followed = 0; ahead.TryPop(out var name);)
        {
            var next = name switch { "." => current, ".." => Path.GetDirectoryName(current) ?? current, _ => Path.Combine(current, name) };
            if (name is "." or ".." || new FileInfo(next).LinkTarget is not { } target)
            {
                current = next;
                continue;
            }
            if (++followed > 40)
                throw new IOException($"Too many links on {path}");
            if (Path.IsPathRooted(target))
                current = Path.GetPathRoot(target)!;
            foreach (var part in Names(target).Reverse())
                ahead.Push(part);
        }
        return current;
    }

    private static string[] Names(string path) => path[Path.GetPathRoot(path)!.Length..]
        .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Whether two paths that differ only in letter case name one existing directory: where they differ, the
    /// folder holding them finds <paramref name="given"/>'s spelling without listing it as an entry of its own.
    /// </summary>
    internal static bool OneDirectory(string given, string registered)
    {
        var x = Segments(given);
        var y = Segments(registered);
        if (x.Count != y.Count) return false;
        var parent = x[0];
        try
        {
            for (var i = 1; i < x.Count; i++)
            {
                var current = Path.Combine(parent, x[i]);
                if (x[i] != y[i] && (!Directory.Exists(current)
                        || Directory.EnumerateFileSystemEntries(parent).Any(entry => Path.GetFileName(entry) == x[i])))
                    return false;
                parent = current;
            }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal static bool ScopeSame(string a, string b) => new ScopeSelection(b).MatchesFile(a);

    internal static bool ScopeWithin(string path, string scope) => new ScopeSelection(scope).Contains(path);

    internal sealed class ScopeSelection(string scope, Func<string, IEnumerable<string>> enumerate)
    {
        private readonly List<string> _scope = Segments(scope);
        private Dictionary<string, HashSet<string>>? _listings;

        internal ScopeSelection(string scope) : this(scope, Directory.EnumerateFileSystemEntries) { }

        internal bool MatchesFile(string path)
        {
            var parts = Segments(path);
            return parts.Count == _scope.Count &&
                MatchingPrefix(parts, (a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase));
        }

        internal bool Contains(string path)
        {
            var parts = Segments(path);
            return _scope.Count <= parts.Count &&
                MatchingPrefix(parts, (a, b) => a.ToLowerInvariant() == b.ToLowerInvariant());
        }

        private bool MatchingPrefix(List<string> path, Func<string, string, bool> caseless)
        {
            var parent = "";
            for (var i = 0; i < _scope.Count; i++)
            {
                var (a, b) = (path[i], _scope[i]);
                if (a != b && (!caseless(a, b) || ListsBoth(parent, a, b)))
                    return false;
                parent = i == 0 ? a : Path.Combine(parent, a);
            }
            return true;
        }

        private bool ListsBoth(string directory, string a, string b)
        {
            if (directory.Length == 0) return false;
            _listings ??= new(StringComparer.Ordinal);
            if (!_listings.TryGetValue(directory, out var names))
            {
                try
                {
                    names = enumerate(directory).Select(entry => Path.GetFileName(entry)).ToHashSet(StringComparer.Ordinal);
                    _listings.Add(directory, names);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    return false;
                }
            }
            return names.Contains(a) && names.Contains(b);
        }
    }

    private static List<string> Segments(string path)
    {
        var full = Full(path);
        var root = Path.GetPathRoot(full)!;
        var segments = new List<string> { root };
        segments.AddRange(full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries));
        return segments;
    }

    private static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
