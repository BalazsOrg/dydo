namespace DynaDocs.Utils;

using System.ComponentModel;
using System.Runtime.InteropServices;

internal static class InstalledProgram
{
    public static string? Find(string name) => Find(name, Environment.GetEnvironmentVariable("PATH"));

    public static string? Find(string name, string? path) =>
        Path.GetFileName(name) != name
            ? null
            : (path ?? "").Split(Path.PathSeparator)
                .Where(Path.IsPathFullyQualified)
                .Select(folder => Path.Combine(folder, FileName(name)))
                .FirstOrDefault(CanRun);

    public static string Require(string name, string advice = "")
    {
        const int fileNotFound = 2;
        return Find(name) ?? throw new Win32Exception(fileNotFound, $"no {name} on PATH{advice}");
    }

    private static string FileName(string name) => OperatingSystem.IsWindows() && !Path.HasExtension(name) ? name + ".exe" : name;

    private static bool CanRun(string path)
    {
        const int execute = 1;
        return OperatingSystem.IsWindows() ? File.Exists(path) : !Directory.Exists(path) && Access(path, execute) == 0;
    }

    [DllImport("libc", EntryPoint = "access")]
    private static extern int Access([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int mode);
}
