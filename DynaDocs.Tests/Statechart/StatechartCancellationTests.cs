namespace DynaDocs.Tests.Statechart;

using DynaDocs.Tests.EndToEnd;
using Dytest.TestTags;
using static StatechartRows;

[Collection("EndToEnd")]
public sealed class StatechartCancellationTests : IDisposable
{
    private static readonly IReadOnlyDictionary<string, string> NpmLifetime =
        new Dictionary<string, string> { ["DYDO_STATECHART_NPM_LIFETIME"] = "1" };
    private readonly StatechartSandbox _sandbox;

    public StatechartCancellationTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        Model(_sandbox);
    }

    public void Dispose() => _sandbox.Dispose();

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §5 an invocation cancelled through its npm lifetime exits non-success and plans, saves and installs nothing")]
    [Trait("Job", "contract: DR 062 §5 an invocation cancelled through its npm lifetime exits non-success and plans, saves and installs nothing")]
    public void AnInvocationCancelledByItsNpmLifetime_PlansNothing()
    {
        var result = CancelledWhileWaiting([Spec]);

        Assert.True(result.ExitCode == 130, Describe(result));
        Assert.Contains("cancelled", result.Stderr);
        Assert.Equal("", result.Stdout);
        Assert.Empty(SavedRequests(_sandbox));
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md resume + DR 062 §5 a resume cancelled through its npm lifetime keeps its pending request, completes nothing and publishes nothing")]
    [Trait("Job", "contract: dydo-commands-utilities.md resume + DR 062 §5 a resume cancelled through its npm lifetime keeps its pending request, completes nothing and publishes nothing")]
    public void AResumeCancelledByItsNpmLifetime_KeepsItsPendingRequest()
    {
        var request = Request(_sandbox);
        var folder = Path.GetDirectoryName(request)!;

        var result = CancelledWhileWaiting(["resume", "--request", request]);

        Assert.True(result.ExitCode == 130, Describe(result));
        Assert.Contains("pending request retained", result.Stderr);
        Assert.True(File.Exists(request));
        Assert.False(File.Exists(Path.Combine(folder, "completed.json")));
        Assert.False(Directory.Exists(Path.Combine(_sandbox.Project, "spaced model-chart")));
        Assert.Empty(_sandbox.Server.Requests);
    }

    private (int ExitCode, string Stdout, string Stderr) CancelledWhileWaiting(string[] arguments)
    {
        var release = Directory.CreateDirectory(_sandbox.Inside(_sandbox.ManagedRoot("assets"), Assets.Release)).FullName;
        using var held = new FileStream(Path.Combine(release, ".extract.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var process = _sandbox.Start(arguments, extra: NpmLifetime);
        process.StandardInput.Close();
        return StatechartSandbox.Finish(process, arguments);
    }
}
