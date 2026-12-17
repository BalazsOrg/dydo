namespace DynaDocs.Tests.Statechart;

using System.Diagnostics;
using System.Net;
using DynaDocs.Tests.EndToEnd;

/// <summary>
/// The shared statechart fixtures, proved where no command row can: the fake download server
/// serves what a row registers and refuses a tunnel to the network; the sandbox gives dydo a PATH
/// of stand-ins only and no machine variable that names a prerequisite, managed root or proxy
/// bypass; the stand-ins answer their probes and log their calls.
/// </summary>
[Collection("EndToEnd")]
public sealed class StatechartFixtureTests(EndToEndFixture fixture) : IDisposable
{
    private readonly StatechartSandbox _sandbox = new(fixture.DllPath);

    public void Dispose() => _sandbox.Dispose();

    [Fact]
    [Trait("Job", "fixture: the fake download server serves registered bytes on loopback and logs the request")]
    public async Task FakeServer_ServesRegisteredBytesOnLoopback()
    {
        var url = _sandbox.Server.Serve("/locked/tool.zip", [1, 2, 3]);
        using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false });

        Assert.StartsWith("http://127.0.0.1:", url);
        Assert.Equal([1, 2, 3], await client.GetByteArrayAsync(url));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(_sandbox.Server.Address + "/other")).StatusCode);
        Assert.Equal(["GET /locked/tool.zip", "GET /other"], _sandbox.Server.Requests);
    }

    [Fact]
    [Trait("Job", "fixture: as the proxy, the fake download server refuses every HTTPS tunnel and logs it")]
    public async Task FakeServer_AsTheProxy_RefusesAnHttpsTunnel()
    {
        var proxy = new WebProxy(_sandbox.Server.Address) { BypassProxyOnLocal = false };
        using var client = new HttpClient(new SocketsHttpHandler { Proxy = proxy, UseProxy = true });

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://example.invalid/tool.zip"));
        Assert.Equal(["CONNECT example.invalid:443"], _sandbox.Server.Requests);
    }

    [Fact]
    [Trait("Job", "fixture: the sandbox hands dydo only stand-ins, scratch homes and the fake proxy")]
    public void Sandbox_PointsEveryMachineInputIntoTheScratchFolder()
    {
        var variables = _sandbox.Variables();

        Assert.Equal(_sandbox.Bin, variables["PATH"]);
        foreach (var name in new[] { "HOME", "XDG_CACHE_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", "XDG_CONFIG_HOME", "TMPDIR" })
            Assert.StartsWith(_sandbox.Root + Path.DirectorySeparatorChar, variables[name]);
        foreach (var name in new[] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "http_proxy", "https_proxy", "all_proxy" })
            Assert.Equal(_sandbox.Server.Address, variables[name]);
        foreach (var name in new[] { "JAVA", "TLA2TOOLS", "NO_PROXY", "no_proxy" })
            Assert.Null(variables[name]);
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>()
            .Where(name => name.StartsWith("DYDO_", StringComparison.Ordinal) || name.StartsWith("JAVA_", StringComparison.Ordinal)))
            Assert.Null(variables[name]);
    }

    [Fact]
    [Trait("Job", "fixture: a stand-in runtime answers its version probe and logs every other call")]
    public void StandIns_AnswerTheirProbeAndLogTheirCalls()
    {
        var node = StatechartStandInRuntimes.WriteNode(_sandbox.Bin);
        var java = StatechartStandInRuntimes.WriteJava(_sandbox.Bin, "17.0.1");

        Assert.Equal(("v22.18.0\n", ""), Run(node, "--version"));
        Assert.Equal(("", "openjdk version \"17.0.1\"\n"), Run(java, "-version"));
        Assert.Equal(("stand-in node ran\n", ""), Run(node, "script.mjs", "--root", "it's here"));
        Assert.Equal(["script.mjs --root it's here"], StatechartStandInRuntimes.Calls(_sandbox.Bin, "node"));
        Assert.Empty(StatechartStandInRuntimes.Calls(_sandbox.Bin, "java"));
    }

    private (string Stdout, string Stderr) Run(string path, params string[] arguments)
    {
        var start = new ProcessStartInfo(path) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.Environment["PATH"] = _sandbox.Bin;
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (stdout.Result, stderr.Result);
    }
}
