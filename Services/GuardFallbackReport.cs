namespace DynaDocs.Services;

using System.Globalization;
using DynaDocs.Services.GuardClient;

/// <summary>
/// What <c>dydo check</c> says about guard fallbacks (DR 075 §8): how many of this project's guard calls fell back since
/// its last check, with their most common causes. It is never a finding, so the check passes whatever it counts. A
/// report marks what it counted as seen, in the project's own local state; the user's log stays as it was.
/// </summary>
public static class GuardFallbackReport
{
    private const int CausesShown = 3;
    private const string MarkFile = "guard-fallbacks-checked";

    /// <summary>The user's fallback log; a test points it at one of its own.</summary>
    internal static GuardFallbackLog Log { get; set; } = new(GuardDaemonEndpoint.ForUser());

    /// <summary>The line for the project at <paramref name="startPath"/>; null when none of its calls fell back since its last check.</summary>
    public static string? Take(string startPath)
    {
        var config = new ConfigService();
        var projectRoot = config.GetProjectRoot(startPath);
        if (projectRoot == null)
            return null;

        IReadOnlyList<GuardFallbackEntry> entries;
        try
        {
            entries = Log.Read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"Guard fallbacks: could not read {Log.Path}: {ex.Message}";
        }

        var mark = Path.Combine(config.GetDydoRoot(startPath), "_system", ".local", MarkFile);
        var since = SeenUntil(mark);
        var counted = entries.Where(entry => SameRoot(entry.ProjectRoot, projectRoot) && (since == null || entry.Time > since)).ToList();
        if (counted.Count == 0)
            return null;

        var causes = counted.GroupBy(entry => entry.Cause)
            .OrderByDescending(cause => cause.Count()).ThenBy(cause => cause.Key, StringComparer.Ordinal)
            .Take(CausesShown).Select(cause => $"{cause.Key} {cause.Count()}");
        var line = $"Guard fallbacks since the last check: {counted.Count} ({string.Join(", ", causes)}). Log: {Log.Path}";
        return line + MarkSeen(mark, counted.Max(entry => entry.Time));
    }

    private static DateTimeOffset? SeenUntil(string mark) =>
        File.Exists(mark) && DateTimeOffset.TryParse(File.ReadAllText(mark).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var seen)
            ? seen
            : null;

    private static string MarkSeen(string mark, DateTimeOffset until)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(mark)!);
            File.WriteAllText(mark, until.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
            return "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $" They could not be marked as seen: {ex.Message}";
        }
    }

    private static bool SameRoot(string? logged, string projectRoot) =>
        logged != null && string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(logged)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectRoot)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
