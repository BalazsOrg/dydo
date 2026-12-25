namespace DynaDocs.Services.Statechart;

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

internal static partial class StatechartRuntime
{
    public static string Identifier { get; } = Portable(RuntimeInformation.RuntimeIdentifier, RunsOnGlibc());

    // QUIRK(.NET): a distribution's own build reports its name, such as fedora.43-x64, where Microsoft's reports linux-x64.
    internal static string Portable(string runtime, bool glibc) => glibc ? Distribution().Replace(runtime, "linux-") : runtime;

    // The name does not say which libc the host has. The one loaded in this process does: only glibc exports this symbol.
    private static bool RunsOnGlibc() => OperatingSystem.IsLinux() &&
        NativeLibrary.TryGetExport(NativeLibrary.GetMainProgramHandle(), "gnu_get_libc_version", out _);

    // Everything before the architecture, unless the name itself is portable or musl's: linux-x64, linux-musl-x64, alpine.3.24-x64.
    [GeneratedRegex(@"\A(?!(linux|alpine)\b).+-(?=[^-]+\z)")]
    private static partial Regex Distribution();
}
