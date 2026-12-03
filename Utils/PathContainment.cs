namespace DynaDocs.Utils;

/// <summary>
/// Whether one filesystem path is, or lies inside, another. Paths compare case-insensitively
/// on Windows and case-sensitively elsewhere, so on Linux <c>docs/guides</c> and
/// <c>docs/Guides</c> are two places. A path a user typed goes through <see cref="OnDisk"/>
/// first, so on a case-folding volume (macOS by default) its spelling matches the stored one.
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
    /// The full path, each segment spelled as its directory lists it. A segment that exists
    /// exactly is kept; otherwise the listed name that differs only in case replaces it, which
    /// happens only where the volume folds case. Segments that cannot be listed stay as given.
    /// </summary>
    internal static string OnDisk(string path)
    {
        var full = Path.GetFullPath(path);
        var resolved = Path.GetPathRoot(full)!;
        foreach (var segment in full[resolved.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            resolved = Path.Combine(resolved, StoredName(resolved, segment));
        return resolved;
    }

    private static string StoredName(string directory, string segment)
    {
        try
        {
            var names = Directory.EnumerateFileSystemEntries(directory).Select(entry => Path.GetFileName(entry)).ToList();
            return names.Find(name => name == segment)
                ?? names.Find(name => string.Equals(name, segment, StringComparison.OrdinalIgnoreCase))
                ?? segment;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return segment;
        }
    }

    private static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
