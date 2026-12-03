namespace DynaDocs.Utils;

/// <summary>
/// Whether one filesystem path is, or lies inside, another, the way the volume sees it.
/// Two paths that differ only in case are asked of the filesystem, segment by segment: two
/// names a directory stores are two places (Linux, or a case-sensitive Windows directory),
/// and a spelling the volume folds onto a stored name is that name (Windows, macOS by
/// default). Where the volume cannot be asked (a segment that does not exist yet, or a
/// directory that cannot be listed), segments compare by the platform default,
/// <see cref="Comparison"/>.
/// </summary>
internal static class PathContainment
{
    internal static StringComparison Comparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    internal static bool Same(string a, string b)
    {
        var x = Full(a);
        var y = Full(b);
        if (x == y) return true;
        if (!string.Equals(x, y, StringComparison.OrdinalIgnoreCase)) return false;
        return SameSegments(Resolve(x), Resolve(y));
    }

    internal static bool Within(string path, string root)
    {
        var p = Full(path);
        var r = Full(root);
        // A volume root such as "/" or "C:\" already ends in its separator; never double it.
        var parent = Path.EndsInDirectorySeparator(r) ? r : r + Path.DirectorySeparatorChar;
        if (p == r || p.StartsWith(parent, StringComparison.Ordinal)) return true;
        if (!string.Equals(p, r, StringComparison.OrdinalIgnoreCase) && !p.StartsWith(parent, StringComparison.OrdinalIgnoreCase))
            return false;
        var rootSegments = Resolve(r);
        var pathSegments = Resolve(p);
        return rootSegments.Count <= pathSegments.Count && SameSegments(rootSegments, pathSegments.Take(rootSegments.Count).ToList());
    }

    private readonly record struct Segment(string Name, bool Stored);

    private static bool SameSegments(List<Segment> x, List<Segment> y) =>
        x.Count == y.Count && x.Zip(y).All(pair => SameSegment(pair.First, pair.Second));

    private static bool SameSegment(Segment s, Segment t) =>
        s.Name == t.Name || (!(s.Stored && t.Stored) && string.Equals(s.Name, t.Name, Comparison));

    private static List<Segment> Resolve(string full)
    {
        var directory = Path.GetPathRoot(full)!;
        var segments = new List<Segment> { new(directory, false) };
        foreach (var name in full[directory.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var stored = StoredName(directory, name);
            segments.Add(new(stored ?? name, stored != null));
            directory = Path.Combine(directory, stored ?? name);
        }
        return segments;
    }

    // The name the directory stores for this segment, or null when the volume cannot say.
    private static string? StoredName(string directory, string name)
    {
        try
        {
            var names = Directory.EnumerateFileSystemEntries(directory).Select(entry => Path.GetFileName(entry)).ToList();
            if (names.Contains(name, StringComparer.Ordinal)) return name;
            // Not listed under this spelling, yet it opens: the volume folds case onto a stored name.
            return Path.Exists(Path.Combine(directory, name))
                ? names.Find(stored => string.Equals(stored, name, StringComparison.OrdinalIgnoreCase))
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
