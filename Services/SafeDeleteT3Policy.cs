namespace DynaDocs.Services;

using DynaDocs.Utils;
using System.Text.Json;

internal sealed class SafeDeleteT3Policy(string? settingsPath = null) : ISafeDeleteT3Policy
{
    private static readonly T3Claim InFolder = new(Certain: true, "it is in T3's worktree folder");

    public T3Claim? Claim(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var baseDirectory = Environment.GetEnvironmentVariable("T3CODE_HOME") ?? Path.Combine(home, ".t3");
        var roots = new List<string> { Path.Combine(home, ".t3", "worktrees"), Path.Combine(baseDirectory, "worktrees") };
        var settingsFiles = settingsPath != null ? new[] { settingsPath } : new[]
        {
            Path.Combine(home, ".t3", "userdata", "settings.json"),
            Path.Combine(baseDirectory, "userdata", "settings.json"),
            Path.Combine(baseDirectory, "dev", "settings.json")
        };
        try
        {
            // T3's own folder name tells, whatever its settings say or whether they can be read.
            if (Path.GetFullPath(path).Replace('\\', '/').Contains("/.t3/worktrees/", PathContainment.Comparison)) return InFolder;
            if (!Path.IsPathFullyQualified(baseDirectory)) throw new InvalidDataException("T3CODE_HOME is not host-absolute");
            foreach (var settings in settingsFiles.Distinct())
            {
                SafeDeletePaths.NoLinks(settings);
                string json;
                try { json = File.ReadAllText(settings); }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { continue; }
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("settings must be an object");
                if (document.RootElement.TryGetProperty("worktreesDirectory", out var current))
                    roots.Add(Root(current, home, baseDirectory));
                if (document.RootElement.TryGetProperty("previousWorktreesDirectories", out var previous))
                    roots.AddRange(previous.EnumerateArray().Select(value => Root(value, home, baseDirectory)));
            }
            foreach (var root in roots) SafeDeletePaths.NoLinks(root);
            return roots.Any(root => PathContainment.Within(path, root)) ? InFolder : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException)
        {
            return new(Certain: false, $"T3's settings cannot be read, so whether T3 manages it is unknown ({ex.Message})");
        }
    }

    private static string Root(JsonElement value, string home, string baseDirectory)
    {
        var path = value.GetString() ?? throw new InvalidDataException("null T3 worktree root");
        if (path.Length == 0) return Path.Combine(baseDirectory, "worktrees");
        if (path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
            path = Path.Combine(home, path[2..]);
        if (!Path.IsPathFullyQualified(path) || Path.GetFullPath(path).TrimEnd('\\', '/') == Path.GetPathRoot(path)?.TrimEnd('\\', '/'))
            throw new InvalidDataException("T3 worktree root must be an absolute non-root directory");
        SafeDeletePaths.NoLinks(path);
        return Path.GetFullPath(path);
    }
}
