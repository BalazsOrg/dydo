namespace DynaDocs.Tests.Map;

using System.Diagnostics;
using System.Text.RegularExpressions;
using DynaDocs.Services.Map;

/// <summary>
/// One <c>dydo map --no-browser</c> run as its own process, with the case's isolated environment and
/// working directory. It runs the very <c>dydo.dll</c> this test host loaded, from the active build
/// (Debug or Release), under the <c>dotnet</c> host running the tests, so no <c>PATH</c> lookup and no
/// other build is involved (DYD-3384). It serves on loopback until disposed, which kills it.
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
        var dydo = typeof(MapServer).Assembly.Location;
        if (!File.Exists(Path.ChangeExtension(dydo, ".runtimeconfig.json")))
            throw new InvalidOperationException($"{dydo} has no runtimeconfig beside it, so it cannot run as the CLI");
        var start = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(dydo);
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
