namespace DynaDocs.Services.Statechart;

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

internal static partial class StatechartRuntime
{
    public static string Identifier { get; } = Portable(RuntimeInformation.RuntimeIdentifier, RunsOnGlibc());

    // QUIRK(.NET): a distribution's own build reports its name, such as fedora.43-x64, where Microsoft's reports linux-x64.
    internal static string Portable(string runtime, bool glibc) => glibc ? Distribution().Replace(runtime, "linux-") : runtime;

    // The name does not say which libc the host has, so libc.so.6 is asked for glibc's own symbol. musl's loader answers to
    // that name with musl itself, which has no such symbol. The process as a whole can have it on musl too, from gcompat.
    private static bool RunsOnGlibc() => OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libc.so.6", out var libc) &&
        NativeLibrary.TryGetExport(libc, "gnu_get_libc_version", out _);

    // Everything before the architecture, unless the name itself is portable or musl's: linux-x64, linux-musl-x64, alpine.3.24-x64.
    [GeneratedRegex(@"\A(?!(linux|alpine)\b).+-(?=[^-]+\z)")]
    private static partial Regex Distribution();
}
