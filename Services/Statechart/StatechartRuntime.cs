namespace DynaDocs.Services.Statechart;

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

internal static partial class StatechartRuntime
{
    // QUIRK(.NET): Ubuntu's own build reports its release, such as ubuntu.26.04-x64, where Microsoft's reports linux-x64.
    public static string Identifier { get; } = UbuntuRelease().Replace(RuntimeInformation.RuntimeIdentifier, "linux-");

    [GeneratedRegex(@"\Aubuntu\.\d+\.\d+-")]
    private static partial Regex UbuntuRelease();
}
