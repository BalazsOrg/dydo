namespace DynaDocs.Utils;

using System.ComponentModel;
using System.Runtime.InteropServices;

/// <summary>
/// Finds an installed program on PATH alone. For a bare name, .NET and Windows look beside dydo's own file, in the current
/// folder and, on Windows, in the system folders before PATH, so a repository that holds a file called <c>git</c> would have
/// dydo run it, and believe it (DYD-4236). Whatever starts a program by its name asks here first and starts the full path.
/// An entry that cannot run, such as the broken link a removed tool leaves, is passed over: a lookup that throws would make
/// the guard allow the call.
/// </summary>
internal static class InstalledProgram
{
    /// <param name="name">A bare name; one that holds a folder or a drive is not looked for.</param>
    /// <returns>The program's full path, or null when no folder that PATH names in full holds a file of that name this user can run.</returns>
    public static string? Find(string name) => Find(name, Environment.GetEnvironmentVariable("PATH"));

    /// <inheritdoc cref="Find(string)"/>
    /// <param name="name">A bare name; one that holds a folder or a drive is not looked for.</param>
    /// <param name="path">The folders to search, in PATH's own form. An empty or relative one means the current folder or one below it, and is passed over.</param>
    public static string? Find(string name, string? path) =>
        Path.GetFileName(name) != name
            ? null
            : (path ?? "").Split(Path.PathSeparator)
                .Where(Path.IsPathFullyQualified)
                .Select(folder => Path.Combine(folder, FileName(name)))
                .FirstOrDefault(CanRun);

    /// <param name="name">A bare name.</param>
    /// <param name="advice">What the error says after its reason.</param>
    /// <returns>The program's full path.</returns>
    /// <exception cref="Win32Exception">It is not on PATH: the kind of error that starting it would give.</exception>
    public static string Require(string name, string advice = "")
    {
        const int fileNotFound = 2;
        return Find(name) ?? throw new Win32Exception(fileNotFound, $"no {name} on PATH{advice}");
    }

    // Windows adds .exe, and only that, to a name without an extension.
    private static string FileName(string name) => OperatingSystem.IsWindows() && !Path.HasExtension(name) ? name + ".exe" : name;

    // The system's own answer for this user; a broken link or a loop is simply no.
    private static bool CanRun(string path)
    {
        const int execute = 1;
        return OperatingSystem.IsWindows() ? File.Exists(path) : !Directory.Exists(path) && Access(path, execute) == 0;
    }

    [DllImport("libc", EntryPoint = "access")]
    private static extern int Access([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int mode);
}
