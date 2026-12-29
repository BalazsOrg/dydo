namespace DynaDocs.Services;

using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

/// <summary>
/// The only way from dydo's own process to a network, loopback included. dydo starts on a .NET with a hole in its
/// certificate checks, so that the guard works there too, but on such a .NET nothing here opens (DYD-4953).
/// NetworkGateTests fails when other code uses a network type. Programs dydo starts, such as git and gh, bring their own TLS.
/// </summary>
internal static partial class NetworkGate
{
    private const string Cure = "Install .NET runtime 10.0.16 or a later 10.x; `dotnet --list-runtimes` shows what you have.";

    private static readonly string Runtime = RuntimeInformation.FrameworkDescription;

    private static readonly string Hole = $"{Runtime} is not known to have the fix for CVE-2026-133284, a hole in .NET's certificate checks";

    /// <summary>Why a command that uses the network does not run on this .NET, and the cure; null when it may run.</summary>
    public static string? Refusal { get; } =
        IsCurrent(Runtime) ? null : $"nothing ran. This command uses the network, and {Hole}. {Cure}";

    /// <summary>Whether the command must stop here because of this .NET. It then says so on stderr, by the command's name.</summary>
    public static bool Refuses(string command)
    {
        if (Refusal == null)
            return false;
        Console.Error.WriteLine($"dydo {command}: {Refusal}");
        return true;
    }

    /// <summary>
    /// Warns on stderr. The guard is left out because a host may hand its stderr to the model as the answer, and so are
    /// the calls that a shell's completion and dydo itself make, whose names start with an underscore.
    /// </summary>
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

    // The first release of each .NET with the fix. Every other version, and text this cannot read, counts as old.
    internal static bool IsCurrent(string runtime) =>
        ReleaseRegex().Match(runtime) is { Success: true } match
        && Version.TryParse(match.Groups[1].Value, out var version)
        && version.Major switch
        {
            10 => version >= new Version(10, 0, 16),
            11 => version >= new Version(11, 0, 1),
            _ => false,
        };

    // The last line behind the commands' own refusals: a network call that nobody announced ends here.
    private static void RequireCurrentRuntime()
    {
        if (Refusal != null)
            throw new PlatformNotSupportedException(Refusal);
    }

    [GeneratedRegex(@"^\.NET ([0-9]+\.[0-9]+\.[0-9]+)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseRegex();
}
