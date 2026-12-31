namespace DynaDocs.Services;

using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

internal static partial class NetworkGate
{
    private const string Cure = "Install .NET runtime 10.0.16 or a later 10.x; `dotnet --list-runtimes` shows what you have.";

    private static readonly string Runtime = RuntimeInformation.FrameworkDescription;

    private static readonly string Hole = $"{Runtime} is not known to have the fix for CVE-2026-133284, a hole in .NET's certificate checks";

    public static string? Refusal { get; } = RuntimeRefusal();

    public static bool Refuses(string command)
    {
        if (Refusal == null)
            return false;
        Console.Error.WriteLine($"dydo {command}: {Refusal}");
        return true;
    }

    public static void WarnOnOldRuntime(string[] args)
    {
        if (args is ["guard", ..] or [['_', ..], ..] || Refusal == null)
            return;
        Console.Error.WriteLine($"WARNING: {Hole}. dydo's guard works as always, but every dydo command that uses the network refuses to run. {Cure}");
    }

    public static HttpClient Client(HttpMessageHandler? handler = null, bool disposeHandler = true)
    {
        RequireCurrentRuntime();
        return handler == null ? new HttpClient() : new HttpClient(handler, disposeHandler);
    }

    public static HttpListener Listener()
    {
        RequireCurrentRuntime();
        return new HttpListener();
    }

    public static int FreeLoopbackPort()
    {
        RequireCurrentRuntime();
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    internal static bool IsCurrent(string runtime) =>
        ReleaseRegex().Match(runtime) is { Success: true } match
        && Version.TryParse(match.Groups[1].Value, out var version)
        && version.Major switch
        {
            10 => version >= new Version(10, 0, 16),
            11 => version >= new Version(11, 0, 1),
            _ => false,
        };

    private static string? RuntimeRefusal() =>
        IsCurrent(Runtime) ? null : $"nothing ran. This command uses the network, and {Hole}. {Cure}";

    private static void RequireCurrentRuntime()
    {
        if (Refusal != null)
            throw new PlatformNotSupportedException(Refusal);
    }

    [GeneratedRegex(@"^\.NET ([0-9]+\.[0-9]+\.[0-9]+)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseRegex();
}
