namespace DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The folder every guard case allocates its project and scratch homes under, in-process and
/// spawned. dydo finds its config by walking up from the working directory with no ceiling
/// (<c>ConfigFileLocator.WalkUpForFile</c>), so a <c>dydo.json</c> above a case's project makes
/// <c>dydo init</c> refuse the project and gives a case run outside any project a foreign root to
/// validate and write into. The root is therefore the temp folder when no <c>dydo.json</c> sits in
/// it or above it, and otherwise the folder just above the highest one.
/// </summary>
internal static class FixtureRoot
{
    private const string ConfigFileName = "dydo.json";

    public static string Path { get; } = Below(System.IO.Path.GetTempPath());

    /// <summary>The nearest folder at or above <paramref name="start"/> with no dydo.json at or above it.</summary>
    internal static string Below(string start)
    {
        var root = new DirectoryInfo(start);
        for (var directory = root; directory != null; directory = directory.Parent)
            if (File.Exists(System.IO.Path.Combine(directory.FullName, ConfigFileName)))
                root = directory.Parent
                    ?? throw new InvalidOperationException($"{directory.FullName} holds a dydo.json and has no parent to hold guard fixtures");
        return root.FullName;
    }

    /// <summary>Every dydo.json at or above <paramref name="directory"/>, nearest first.</summary>
    public static IEnumerable<string> ConfigsAtOrAbove(string directory)
    {
        for (var current = new DirectoryInfo(directory); current != null; current = current.Parent)
        {
            var config = System.IO.Path.Combine(current.FullName, ConfigFileName);
            if (File.Exists(config)) yield return config;
        }
    }

    /// <summary>A new, uniquely named folder under the root.</summary>
    public static string CreateFolder(string prefix) =>
        Directory.CreateDirectory(System.IO.Path.Combine(Path, prefix + Guid.NewGuid().ToString("N")[..8])).FullName;

    /// <summary>
    /// Points the process temp folder at the root until disposed, so a base class that allocates
    /// under <see cref="System.IO.Path.GetTempPath"/> allocates under the root.
    /// </summary>
    public static IDisposable AsTempFolder() => new TempFolder(OperatingSystem.IsWindows() ? "TMP" : "TMPDIR", Path);

    private sealed class TempFolder : IDisposable
    {
        private readonly string _name;
        private readonly string? _saved;

        public TempFolder(string name, string value)
        {
            _name = name;
            _saved = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public void Dispose() => Environment.SetEnvironmentVariable(_name, _saved);
    }
}
