namespace DynaDocs.Tests.Statechart;

using DynaDocs.Tests.EndToEnd;

/// <summary>
/// <c>dydo statechart doctor</c> through the built CLI, in a <see cref="StatechartSandbox"/>.
/// Expected values come from <c>dydo/reference/dydo-commands-utilities.md</c> (doctor): exit 2
/// means checking readiness is not established, and the operation changes no PATH, home settings
/// or managed prerequisites, with no downloads. The diagnosis itself is Windows-only in the spec;
/// its rows are the Windows part's (DYD-3326). Off Windows, doctor still answers 2 and touches
/// nothing.
/// </summary>
[Collection("EndToEnd")]
public sealed class StatechartDoctorTests : IDisposable
{
    private readonly StatechartSandbox _sandbox;

    public StatechartDoctorTests(EndToEndFixture fixture) => _sandbox = new StatechartSandbox(fixture.DllPath);

    public void Dispose() => _sandbox.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "contract: dydo-commands-utilities.md doctor exits 2, claims no readiness, downloads nothing and changes no PATH, home or managed state")]
    public void Doctor_ExitsTwoWithoutReadinessAndChangesNothing(bool compatibleRuntimesOnPath)
    {
        if (compatibleRuntimesOnPath)
        {
            StatechartStandInRuntimes.WriteNode(_sandbox.Bin);
            StatechartStandInRuntimes.WriteJava(_sandbox.Bin);
        }
        var before = _sandbox.Snapshot();

        var result = _sandbox.Run(["doctor"]);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}");
        Assert.DoesNotContain("\"ready\":true", result.Stdout.Replace(" ", ""));
        Assert.Equal(before, _sandbox.Snapshot());
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
        Assert.Empty(StatechartStandInRuntimes.Calls(_sandbox.Bin, "node"));
        Assert.Empty(StatechartStandInRuntimes.Calls(_sandbox.Bin, "java"));
        Assert.Empty(_sandbox.Server.Requests);
    }
}
