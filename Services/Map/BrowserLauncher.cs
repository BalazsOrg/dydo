namespace DynaDocs.Services.Map;

using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Utils;

internal static class BrowserLauncher
{
    public static void Open(Uri url, Func<ProcessStartInfo, Process?> start)
    {
        try
        {
            using var process = start(StartInfo(url, OperatingSystem.IsWindows(), OperatingSystem.IsMacOS()));
        }
        catch (Win32Exception)
        {
            Console.Error.WriteLine("Could not open a browser; open the URL above yourself.");
        }
    }

    internal static ProcessStartInfo StartInfo(Uri url, bool windows, bool macOS)
    {
        if (windows)
            return new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true };

        var startInfo = new ProcessStartInfo(InstalledProgram.Require(macOS ? "open" : "xdg-open"));
        startInfo.ArgumentList.Add(url.AbsoluteUri);
        return startInfo;
    }
}
