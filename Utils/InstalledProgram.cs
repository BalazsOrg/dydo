namespace DynaDocs.Utils;

using System.ComponentModel;

/// <summary>
/// Finds an installed program on PATH alone. Started by a bare name, .NET and Windows both look in the current folder
/// first, so a repository that holds a file called <c>git</c> would have dydo run it, and believe it (DYD-4236). Whatever
/// starts a program by its name asks here first and starts the full path.
/// </summary>
internal static class InstalledProgram
{
    private const UnixFileMode Executable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    /// <returns>The program's full path, or null when no folder that PATH names in full holds a file of that name that can run.</returns>
    public static string? Find(string name) => Find(name, Environment.GetEnvironmentVariable("PATH"));

    /// <inheritdoc cref="Find(string)"/>
    /// <param name="path">The folders to search, in PATH's own form. An empty or relative one means the current folder or one below it, and is passed over.</param>
    public static string? Find(string name, string? path) =>
        (path ?? "").Split(Path.PathSeparator)
            .Select(folder => folder.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, FileName(name)))
            .FirstOrDefault(CanRun);

    /// <returns>The program's full path.</returns>
    /// <exception cref="Win32Exception">It is not on PATH: the error that starting it would give.</exception>
    public static string Require(string name)
    {
        const int fileNotFound = 2;
        return Find(name) ?? throw new Win32Exception(fileNotFound, $"no {name} on PATH");
    }

    // Windows adds .exe, and only that, to a name without an extension.
    private static string FileName(string name) => OperatingSystem.IsWindows() && !Path.HasExtension(name) ? name + ".exe" : name;

    private static bool CanRun(string path) =>
        File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & Executable) != 0);
}
