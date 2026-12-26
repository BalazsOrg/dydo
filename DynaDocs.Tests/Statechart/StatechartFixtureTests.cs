namespace DynaDocs.Tests.Statechart;

using System.Net;
using DynaDocs.Tests.EndToEnd;

/// <summary>
/// The two shared-fixture guarantees no command row can show, each the fixture pitfall it guards
/// (DYD-1734 step 13): the sandbox gives dydo no machine variable that names a runtime, prerequisite,
/// managed root or proxy bypass, and the fake server, as every spawned dydo's proxy, refuses an HTTPS
/// tunnel. That the fake serves and logs what a row registers, and that the stand-ins answer and log,
/// is shown by every install and install-skill row that uses them.
/// </summary>
[Collection("EndToEnd")]
public sealed class StatechartFixtureTests(EndToEndFixture fixture) : IDisposable
{
    private readonly StatechartSandbox _sandbox = new(fixture.DllPath);

    public void Dispose() => _sandbox.Dispose();

    [Fact]
    [Trait("Job", "trap: DYD-1781 a sandbox that passes on the machine's PATH, homes, temp folder, prerequisite overrides or proxy bypass lets a row read the machine's own runtimes and state, or reach the network")]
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
    [Trait("Job", "trap: DYD-1781 a fixture proxy that tunnels HTTPS lets a locked download reach the network")]
    public async Task FakeServer_AsTheProxy_RefusesAnHttpsTunnel()
    {
        var proxy = new WebProxy(_sandbox.Server.Address) { BypassProxyOnLocal = false };
        using var client = new HttpClient(new SocketsHttpHandler { Proxy = proxy, UseProxy = true });

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://example.invalid/tool.zip"));
        Assert.Equal(["CONNECT example.invalid:443"], _sandbox.Server.Requests);
    }
}
