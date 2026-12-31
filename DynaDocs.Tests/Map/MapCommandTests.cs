namespace DynaDocs.Tests.Map;

using System.Net;
using DynaDocs.Services.Map;
using Dytest.TestTags;

public sealed class MapCommandTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();

    private FakeLinear Linear => _case.Linear;

    private LinearIsolation Env => _case.Env;

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map, DR 052 §2 (no key: the key help, exit 2, before any network call)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map, DR 052 §2 (no key: the key help, exit 2, before any network call)")]
    [InlineData(null, "--no-browser")]
    [InlineData("", "--no-browser")]
    [InlineData("   ", "--no-browser")]
    [InlineData(null, null)]
    public async Task WithoutAKey_ItPrintsHowToCreateOne_AndExits2BeforeAnyNetworkCall(string? key, string? option)
    {
        Env.Set("LINEAR_API_KEY", key);

        var (code, stdout, stderr) = await MapRun.Serve(_ => Task.CompletedTask, option is null ? [] : [option]);

        Assert.Equal(2, code);
        Assert.Contains("Settings > Account > Security & access", stderr);
        Assert.Contains("Personal API keys", stderr);
        Assert.Contains("$env:LINEAR_API_KEY = '<your key>'", stderr);
        Assert.Contains("[Environment]::SetEnvironmentVariable('LINEAR_API_KEY', $env:LINEAR_API_KEY, 'User')", stderr);
        Assert.Contains("export LINEAR_API_KEY='<your key>'", stderr);
        Assert.Empty(stdout);
        Assert.Empty(Linear.Calls);
        Assert.False(File.Exists(Env.Opened));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (serves localhost, prints the URL, --no-browser, runs until Ctrl+C)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (serves localhost, prints the URL, --no-browser, runs until Ctrl+C)")]
    public async Task WithAKey_ItServesLocalhost_PrintsTheUrl_AndRunsUntilCtrlC()
    {
        Uri? served = null;
        var (code, stdout, stderr) = await MapRun.Serve(async browser =>
        {
            served = browser.Url;
            Assert.Equal(HttpStatusCode.OK, (await browser.Get("/")).Status);
        }, "--no-browser");

        Assert.Equal(0, code);
        Assert.NotNull(served);
        Assert.Equal(("http", "localhost", "/"), (served.Scheme, served.Host, served.AbsolutePath));
        Assert.NotEqual(0, served.Port);
        Assert.Contains(served.AbsoluteUri, stdout);
        Assert.DoesNotContain(FakeLinear.Key, stdout + stderr);
        Assert.False(File.Exists(Env.Opened));
    }

    [SkippableFact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (without --no-browser it opens the URL in the default browser)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (without --no-browser it opens the URL in the default browser)")]
    public async Task WithoutNoBrowser_ItOpensTheServedUrl()
    {
        Skip.If(OperatingSystem.IsWindows(), "Windows opens a URL through the shell, which no test can stand in for");
        string? opened = null;

        var (code, stdout, _) = await MapRun.Serve(async browser =>
        {
            opened = await OpenedLine(Env.Opened);
            Assert.Equal(browser.Url.AbsoluteUri, opened);
        });

        Assert.Equal(0, code);
        Assert.Contains(opened!, stdout);
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (the server answers GET only; any other method is refused)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (the server answers GET only; any other method is refused)")]
    [InlineData("POST", "/api/teams")]
    [InlineData("PUT", "/")]
    [InlineData("DELETE", "/api/graph?project=" + LinearJson.ProjectId)]
    [InlineData("PATCH", "/api/saved?project=" + LinearJson.ProjectId)]
    public async Task AnythingButGet_IsRefused_AndNeverReachesLinear(string method, string path)
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Send(new HttpMethod(method), path), "--no-browser");

        Assert.Contains(answer!.Status, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Empty(Linear.Calls);
        Assert.Empty(Env.CacheFiles());
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) not_found 404 for a path the server does not serve")]
    [Trait("Job", "contract: plan API contract (b995a19) not_found 404 for a path the server does not serve")]
    [InlineData("/api/nothing")]
    [InlineData("/assets/missing.js")]
    public async Task AnUnknownPath_IsNotFound_WithoutReadingLinear(string path)
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Get(path), "--no-browser");

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (answer!.Status, answer.ErrorCode));
        Assert.Empty(Linear.Calls);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (a dydo built without the viewer says so at / and in --help)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (a dydo built without the viewer says so at / and in --help)")]
    public async Task TheRootPage_AndHelp_SayWhetherTheViewerWasBuilt()
    {
        var built = typeof(MapServer).Assembly.GetManifestResourceNames().Contains("viewer/dist/index.html");
        var (_, help) = DydoCli.RunCombined("map", "--help");
        Answer? root = null;
        await MapRun.Serve(async browser => root = await browser.Get("/"), "--no-browser");

        Assert.Equal((HttpStatusCode.OK, "text/html"), (root!.Status, root.MediaType));
        Assert.Equal(!built, help.Contains("not built", StringComparison.Ordinal));
        Assert.Equal(!built, root.Body.Contains("not built", StringComparison.Ordinal));
        Assert.Empty(Linear.Calls);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §3 (the server holds the key, so it answers only requests addressed to localhost)")]
    [Trait("Job", "contract: DR 052 §3 (the server holds the key, so it answers only requests addressed to localhost)")]
    public async Task ARequestNamingAnotherHost_IsRefused()
    {
        Answer? foreign = null;
        await MapRun.Serve(async browser =>
            foreign = await browser.Send(HttpMethod.Get, "/api/teams", host: $"attacker.example:{browser.Url.Port}"), "--no-browser");

        Assert.NotEqual(HttpStatusCode.OK, foreign!.Status);
        Assert.DoesNotContain(FakeLinear.Key, foreign.Body);
        Assert.Empty(Linear.Calls);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Trap("a failed bind disposed the listener, so the retry on the next free port failed too (MapServer bind retry)")]
    [Trait("Job", "trap: a failed bind disposed the listener, so the retry on the next free port failed too (MapServer bind retry)")]
    public void APortTakenBetweenProbeAndBind_IsRetriedOnAnother()
    {
        var taken = LoopbackServer.FreePort();
        using var holder = new HttpListener();
        holder.Prefixes.Add($"http://localhost:{taken}/");
        holder.Start();
        var free = LoopbackServer.FreePort();
        var ports = new Queue<int>([taken, free]);

        using var server = new MapServer(new MapApi(new LinearReader(new LinearGraphQL(
            new HttpClient(), Linear.Endpoint, FakeLinear.Key))), new ViewerBundle(_ => null), ports.Dequeue);

        Assert.Equal(new Uri($"http://localhost:{free}/"), server.Start());
    }

    internal static async Task<string?> OpenedLine(string record)
    {
        for (var waited = 0; waited < 200; waited++)
        {
            if (File.Exists(record) && File.ReadAllText(record) is { } text && text.EndsWith('\n'))
                return text.Trim();
            await Task.Delay(50);
        }

        return null;
    }
}
