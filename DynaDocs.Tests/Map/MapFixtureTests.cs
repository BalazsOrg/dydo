namespace DynaDocs.Tests.Map;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The area's fixture, proved where the area rows cannot: each row builds the layout it guards against
/// under a private folder of the fixture root. These rows test <see cref="LinearCase"/>, not dydo.
/// </summary>
public sealed class MapFixtureTests : IDisposable
{
    private readonly string _private = FixtureRoot.CreateFolder("dydo-map-fixture-");

    public void Dispose() => LinkSafeDelete.DeleteTree(_private);

    [SkippableFact]
    [Trait("Job", "trap: DYD-3369 a ':' in the real temp path split the stub PATH, so an opener outside scratch ran")]
    public async Task AColonInTheTempPath_CannotLetAForeignOpenerRun()
    {
        Skip.If(OperatingSystem.IsWindows(), "':' is no filename character on Windows, and PATH there splits on ';'");
        var foreign = Directory.CreateDirectory(Path.Combine(_private, "foreign", "bin")).FullName;
        var sentinel = Path.Combine(_private, "foreign-opener-ran");
        foreach (var name in new[] { "xdg-open", "open" })
        {
            var opener = Path.Combine(foreign, name);
            File.WriteAllText(opener, $"#!/bin/sh\ntouch '{sentinel}'\n");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(opener, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // A real temp path whose folder is "<private>/foreign/bin:tmp": split on ':', it begins with the foreign bin.
        var colon = Directory.CreateDirectory(foreign + ":tmp").FullName;
        using var colonCase = LinearCase.Start(colon);
        string? opened = null;

        var (code, _, _) = await MapRun.Serve(async browser => opened = await MapCommandTests.OpenedLine(colonCase.Env.Opened));

        Assert.Equal(0, code);
        Assert.StartsWith("http://localhost:", opened);
        Assert.False(File.Exists(sentinel));
    }

    [Fact]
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
