namespace DynaDocs.Tests.Map;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

public sealed class MapFixtureTests : IDisposable
{
    private readonly string _private = FixtureRoot.CreateFolder("dydo-map-fixture-");

    public void Dispose() => LinkSafeDelete.DeleteTree(_private);

    [SkippableFact]
    [Feature("dydo.map"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a ':' in the real temp path split the stub PATH, so an opener outside scratch ran")]
    [Trait("Job", "trap: DYD-3369 a ':' in the real temp path split the stub PATH, so an opener outside scratch ran")]
    public async Task AColonInTheTempPath_CannotLetAForeignOpenerRun()
    {
        Skip.If(OperatingSystem.IsWindows(), "':' is no filename character on Windows, and PATH there splits on ';'");
        var foreign = Directory.CreateDirectory(Path.Combine(_private, "foreign", "bin")).FullName;
        var sentinel = Path.Combine(_private, "foreign opener's marker");
        foreach (var name in new[] { "xdg-open", "open" })
            LinearIsolation.WriteOpener(Path.Combine(foreign, name), sentinel);

        var colon = Directory.CreateDirectory(foreign + ":tmp").FullName;
        using var colonCase = LinearCase.Start(colon);
        string? opened = null;

        var (code, _, _) = await MapRun.Serve(async browser => opened = await MapCommandTests.OpenedLine(colonCase.Env.Opened));

        Assert.Equal(0, code);
        Assert.StartsWith("http://localhost:", opened);
        Assert.False(File.Exists(sentinel));
    }

    [Fact]
    [Feature("dydo.map"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a case whose setup failed left the fake's loopback listener running")]
    [Trait("Job", "trap: DYD-3370 a case whose setup failed left the fake's loopback listener running")]
    public async Task AFailedSetup_ClosesTheFake_AndRestoresTheEnvironment()
    {
        var notAFolder = Path.Combine(_private, "a-file");
        File.WriteAllText(notAFolder, "");
        var before = Environment.GetEnvironmentVariable("DYDO_LINEAR_ENDPOINT");
        FakeLinear? made = null;

        Assert.ThrowsAny<IOException>(() => LinearCase.Start(notAFolder, linear => made = linear));

        using var probe = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(10) };
        await Assert.ThrowsAsync<HttpRequestException>(() => probe.GetAsync(made!.Endpoint));
        Assert.Equal(before, Environment.GetEnvironmentVariable("DYDO_LINEAR_ENDPOINT"));
    }

    [Fact]
    [Feature("dydo.map"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("restoring the proxy variables lost one, as Windows folds their case")]
    [Trait("Job", "trap: DYD-3371 restoring the proxy variables lost one, as Windows folds their case")]
    public void EveryProxyVariable_IsRestored_InEachCaseItWasSet()
    {
        var names = OperatingSystem.IsWindows() ? new[] { "HTTP_PROXY" } : ["HTTP_PROXY", "http_proxy"];
        var saved = names.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var name in names)
                Environment.SetEnvironmentVariable(name, $"http://{name.ToLowerInvariant()}.invalid:1");

            LinearCase.Start().Dispose();

            Assert.All(names, name =>
                Assert.Equal($"http://{name.ToLowerInvariant()}.invalid:1", Environment.GetEnvironmentVariable(name)));
        }
        finally
        {
            foreach (var (name, value) in saved)
                Environment.SetEnvironmentVariable(name, value);
        }
    }
}
