namespace DynaDocs.Tests.Map;

using System.Diagnostics;
using System.Text.RegularExpressions;
using DynaDocs.Tests.EndToEnd;

/// <summary>
/// One <c>dydo map --no-browser</c> run as its own process, the built CLI under <c>dotnet</c>, with the
/// case's isolated environment and working directory. It serves on loopback until disposed, which kills it.
/// </summary>
internal sealed partial class MapProcess : IDisposable
{
    private readonly Process _process;

    private MapProcess(Process process, Uri url)
    {
        _process = process;
        Url = url;
    }

    public Uri Url { get; }

    public static async Task<MapProcess> StartAsync(string workingDirectory)
    {
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? Environment.ProcessPath!;
        var start = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(new EndToEndFixture().DllPath);
        start.ArgumentList.Add("map");
        start.ArgumentList.Add("--no-browser");
        var process = Process.Start(start)!;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
            {
                if (ServedUrl().Match(line) is { Success: true } match)
                    return new MapProcess(process, new Uri(match.Value));
            }

            process.WaitForExit(10_000);
            throw new InvalidOperationException($"dydo map ended without a URL: {await process.StandardError.ReadToEndAsync()}");
        }
        catch
        {
            Kill(process);
            throw;
        }
    }

    public void Dispose() => Kill(_process);

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            process.WaitForExit(10_000);
        }
        finally
        {
            process.Dispose();
        }
    }

    [GeneratedRegex(@"http://localhost:[0-9]+/")]
    private static partial Regex ServedUrl();
}
