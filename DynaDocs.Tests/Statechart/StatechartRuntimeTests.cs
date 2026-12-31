namespace DynaDocs.Tests.Statechart;

using System.Runtime.InteropServices;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using Dytest.TestTags;
using static StatechartRows;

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
    [Feature("dydo.statechart"), EndToEndTest, Trap("dydo statechart refused the .NET a glibc distribution builds itself, which names its own release")]
    [InlineData("ubuntu.24.04")]
    [InlineData("ubuntu.26.04")]
    [InlineData("ubuntu.30.10")]
    [InlineData("fedora.43")]
    [InlineData("rhel.9")]
    [InlineData("arch")]
    [InlineData("opensuse-leap.15.6")]
    [Trait("Job", "trap: dydo statechart refused the .NET a glibc distribution builds itself, which names its own release (DYD-2237, DYD-3874)")]
    public void ADotnetBuiltByAGlibcDistribution_PlansThePortableLinuxComponents(string release)
    {
        var architecture = RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

        var plan = Plan(RunOn(release + "-" + architecture));

        var planned = plan["missing"]!.AsArray().Select(item => item!["destination"]!.GetValue<string>()).ToArray();
        Assert.Equal(4, planned.Length);
        Assert.All(planned, destination => Assert.Contains($"/linux-{architecture}/", destination));
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md statechart refuses a platform it has no locked components for, with no plan and no saved request")]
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

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Edge("a musl distribution dydo does not know by name")]
    [InlineData("chimera-x64")]
    [InlineData("postmarketos.25.12-arm64")]
    [Trait("Job", "edge: a musl distribution dydo does not know by name (DYD-3874)")]
    public void AnUnknownDistributionOnMusl_KeepsItsOwnName(string runtime) =>
        Assert.Equal(runtime, StatechartRuntime.Portable(runtime, glibc: false));

    private (int ExitCode, string Stdout, string Stderr) RunOn(string runtime) =>
        _sandbox.Run([Spec], extra: new Dictionary<string, string> { ["DOTNET_RUNTIME_ID"] = runtime });
}
