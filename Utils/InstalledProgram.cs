namespace DynaDocs.Utils;

/// <summary>
/// Finds an installed program by PATH alone. Started by its bare name, .NET and Windows both look in the current folder
/// first, so a checkout that holds a file called <c>git</c> or <c>dytest</c> would run it, and answer for it.
/// </summary>
internal static class InstalledProgram
{
    private const UnixFileMode Executable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    /// <returns>The program's full path, or null when no folder PATH names in full holds it.</returns>
    public static string? Find(string name)
    {
        var file = OperatingSystem.IsWindows() ? name + ".exe" : name;
        return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Select(folder => folder.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, file))
            .FirstOrDefault(IsProgram);
    }

    private static bool IsProgram(string path) =>
        File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & Executable) != 0);
}
