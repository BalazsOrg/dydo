namespace DynaDocs.Tests.Statechart;

using System.Net;
using DynaDocs.Tests.EndToEnd;
using Dytest.TestTags;

[Collection("StatechartProcess")]
public sealed class StatechartFixtureTests(EndToEndFixture fixture) : IDisposable
{
    private readonly StatechartSandbox _sandbox = new(fixture.DllPath);

    public void Dispose() => _sandbox.Dispose();

    [Theory]
    [Feature("dydo.statechart"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a value the row did not write itself, joined to the row's folder, names a file outside it")]
    [InlineData("an absolute part")]
    [InlineData("a part that climbs out")]
    [InlineData("a sibling whose name starts with the row's")]
    [InlineData("a link that leads out")]
    [InlineData("the row's folder itself")]
    [Trait("Job", "trap: DYD-4898 a value the row did not write itself, joined to the row's folder, names a file outside it")]
    public void APathOutsideTheRow_IsRefused_BeforeAnythingIsCreated(string kind)
    {
        if (kind == "a link that leads out") File.CreateSymbolicLink(Path.Combine(_sandbox.Root, "linked"), "/elsewhere");
        var before = Entries();

        Assert.Throws<InvalidOperationException>(() => _sandbox.Inside(_sandbox.Data, kind switch
        {
            "an absolute part" => "/elsewhere/runtime",
            "a part that climbs out" => "../../elsewhere",
            "a sibling whose name starts with the row's" => _sandbox.Root + "-elsewhere",
            "a link that leads out" => "../linked/runtime",
            _ => ".."
        }));

        Assert.Equal(before, Entries());
        Assert.Equal(Path.Combine(_sandbox.Data, "deps", "runtime"), _sandbox.Inside(_sandbox.Data, "deps", "runtime"));

        string[] Entries() => Directory.GetFileSystemEntries(_sandbox.Root, "*", SearchOption.AllDirectories);
    }

    [Theory]
    [Feature("dydo.statechart"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("the machine's runtime name becomes a folder name in fixture paths and fake locks, so DOTNET_RUNTIME_ID could move a row's writes out of its folder")]
    [InlineData("/elsewhere/runtime")]
    [InlineData("../../elsewhere")]
    [InlineData("linux-x64/../../elsewhere")]
    [InlineData("linux-x64/below")]
    [InlineData("win-x64")]
    [Trait("Job", "trap: DYD-4898 the machine's runtime name becomes a folder name in fixture paths and fake locks, so DOTNET_RUNTIME_ID could move a row's writes out of its folder")]
    public void ARuntimeNameTheLockDoesNotName_IsRefused(string name)
    {
        Assert.Throws<PlatformNotSupportedException>(() => StatechartRows.LockedRuntime(name));
        Assert.Equal("linux-x64", StatechartRows.LockedRuntime("linux-x64"));
    }

    [Fact]
    [Feature("dydo.statechart"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a machine variable handed on to dydo, started or in this process, lets a row read or write the machine's own runtimes, state and files, or reach the network")]
    [Trait("Job", "trap: DYD-1781 DYD-4898 a machine variable handed on to dydo, started or in this process, lets a row read or write the machine's own runtimes, state and files, or reach the network")]
    public void VariablesSetOnTheMachine_AreNotHandedToDydo_StartedOrInThisProcess()
    {
        string[] machine = ["DOTNET_RUNTIME_ID", "COREHOST_TRACEFILE", "DOTNET_DbgMiniDumpName", "DYDO_STATECHART_STATE_ROOT",
            "DYDO_STATECHART_NPM_LIFETIME", "JAVA", "TLA2TOOLS", "NO_PROXY", "ANY_OTHER_VARIABLE"];
        var saved = machine.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        foreach (var name in machine) Environment.SetEnvironmentVariable(name, "/elsewhere");
        try
        {
            var started = _sandbox.Launch("dydo", []).Environment.ToDictionary(pair => pair.Key, pair => pair.Value);
            Dictionary<string, string?> inProcess;
            using (new StatechartProcessEnvironment(_sandbox))
                inProcess = Environment.GetEnvironmentVariables().Keys.Cast<string>().ToDictionary(name => name, Environment.GetEnvironmentVariable);

            Assert.All(machine, name => Assert.Equal("/elsewhere", Environment.GetEnvironmentVariable(name)));
            foreach (var environment in new[] { started, inProcess })
            {
                Assert.Equal(["DOTNET_RUNTIME_ID"], environment.Keys.Intersect(machine));
                Assert.Equal(StatechartRows.Rid, environment["DOTNET_RUNTIME_ID"]);
                Assert.Equal(_sandbox.Bin, environment["PATH"]);
                foreach (var name in new[] { "HOME", "XDG_CACHE_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", "XDG_CONFIG_HOME", "TMPDIR" })
                    Assert.StartsWith(_sandbox.Root + Path.DirectorySeparatorChar, environment[name]);
                Assert.DoesNotContain(environment, pair => pair.Key != "DOTNET_ROOT" && pair.Value!.StartsWith('/') &&
                    !pair.Value.StartsWith(_sandbox.Root + "/", StringComparison.Ordinal));
            }
            foreach (var name in new[] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "http_proxy", "https_proxy", "all_proxy" })
                Assert.Equal(_sandbox.Server.Address, started[name]);
        }
        finally
        {
            foreach (var (name, value) in saved) Environment.SetEnvironmentVariable(name, value);
        }
    }

    [Fact]
    [Feature("dydo.statechart"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a fixture proxy that tunnels HTTPS lets a locked download reach the network")]
    [Trait("Job", "trap: DYD-1781 a fixture proxy that tunnels HTTPS lets a locked download reach the network")]
    public async Task FakeServer_AsTheProxy_RefusesAnHttpsTunnel()
    {
        var proxy = new WebProxy(_sandbox.Server.Address) { BypassProxyOnLocal = false };
        using var client = new HttpClient(new SocketsHttpHandler { Proxy = proxy, UseProxy = true });

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://example.invalid/tool.zip"));
        Assert.Equal(["CONNECT example.invalid:443"], _sandbox.Server.Requests);
    }
}
