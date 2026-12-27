namespace DynaDocs.Tests.Statechart;

using System.Runtime.InteropServices;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// The runtime name dydo looks its locked components up by, through the built CLI in a
/// <see cref="StatechartSandbox"/>. <c>DOTNET_RUNTIME_ID</c> makes the .NET host report the name another
/// build of .NET would, so one machine shows them all.
/// </summary>
[Collection("EndToEnd")]
public sealed class StatechartRuntimeTests : IDisposable
{
    private readonly StatechartSandbox _sandbox;

    public StatechartRuntimeTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        Model(_sandbox);
    }

    public void Dispose() => _sandbox.Dispose();

    [Theory]
    [InlineData("ubuntu.24.04")]
    [InlineData("ubuntu.26.04")]
    [InlineData("ubuntu.30.10")]
    [Trait("Job", "trap: DYD-2237 dydo statechart refused the .NET that Ubuntu packages, which names its own release")]
    public void ADotnetBuiltByUbuntu_PlansThePortableLinuxComponents(string release)
    {
        var architecture = RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

        var plan = Plan(RunOn(release + "-" + architecture));

        var planned = plan["missing"]!.AsArray().Select(item => item!["destination"]!.GetValue<string>()).ToArray();
        Assert.Equal(4, planned.Length);
        Assert.All(planned, destination => Assert.Contains($"/linux-{architecture}/", destination));
    }

    [Theory]
    [InlineData("linux-musl-x64")]
    [InlineData("alpine.3.24-x64")]
    [InlineData("ubuntu.26.04-riscv64")]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart refuses a platform it has no locked components for, with no plan and no saved request")]
    public void ARuntimeWithoutLockedComponents_IsRefused_WithoutAPlan(string runtime)
    {
        var result = RunOn(runtime);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Contains("Unsupported statechart runtime", result.Stderr);
        Assert.Equal("", result.Stdout);
        Assert.Empty(SavedRequests(_sandbox));
    }

    private (int ExitCode, string Stdout, string Stderr) RunOn(string runtime) =>
        _sandbox.Run([Spec], extra: new Dictionary<string, string> { ["DOTNET_RUNTIME_ID"] = runtime });
}
