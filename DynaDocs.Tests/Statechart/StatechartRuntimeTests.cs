namespace DynaDocs.Tests.Statechart;

using System.Runtime.InteropServices;
using System.Text.Json;
using DynaDocs.Services.Statechart;

public class StatechartRuntimeTests
{
    [SkippableTheory]
    [Trait("Job", "trap: dydo statechart refused the .NET a glibc distribution builds itself (DYD-2237, DYD-3874)")]
    [InlineData("ubuntu.26.04")]
    [InlineData("fedora.43")]
    [InlineData("rhel.9")]
    [InlineData("arch")]
    [InlineData("opensuse-leap.15.6")]
    public async Task ADotnetBuiltByAGlibcDistribution_PlansThePortableLinuxComponents(string release)
    {
        var architecture = RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();
        using var scope = new StatechartTestDirectory();
        var result = await CheckOn(scope.Path, release + "-" + architecture);
        Assert.True(result.Exit == 3, result.Error);
        using var plan = JsonDocument.Parse(result.Output);
        var planned = plan.RootElement.GetProperty("missing").EnumerateArray()
            .Select(component => component.GetProperty("destination").GetString()!).ToArray();
        Assert.Equal(4, planned.Length);
        Assert.All(planned, destination => Assert.Contains($"/linux-{architecture}/", destination));
    }

    [SkippableTheory]
    [Trait("Job", "trap: reading every runtime name as glibc's would plan downloads that cannot run there (DYD-3874)")]
    [InlineData("linux-musl-x64")]
    [InlineData("alpine.3.24-x64")]
    [InlineData("ubuntu.26.04-riscv64")]
    public async Task ARuntimeWithoutLockedComponents_IsRefused_WithoutAPlan(string runtime)
    {
        using var scope = new StatechartTestDirectory();
        var result = await CheckOn(scope.Path, runtime);
        Assert.Equal(2, result.Exit);
        Assert.Contains("Unsupported statechart runtime", result.Error);
        Assert.False(Directory.Exists(Path.Combine(scope.Path, "state", "requests")));
    }

    // No musl host runs this suite, so the libc's answer is given: a distribution name alone is no evidence of glibc.
    [Theory]
    [Trait("Job", "edge: a musl distribution dydo does not know by name (DYD-3874)")]
    [InlineData("chimera-x64")]
    [InlineData("postmarketos.25.12-arm64")]
    public void AnUnknownDistributionOnMusl_KeepsItsOwnName(string runtime) =>
        Assert.Equal(runtime, StatechartRuntime.Portable(runtime, glibc: false));

    private static Task<(int Exit, string Output, string Error)> CheckOn(string root, string runtime)
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "Only a Linux .NET reports these runtimes.");
        var start = StatechartTestBinary.Start();
        Skip.IfNot(File.Exists(Path.ChangeExtension(start.FileName, ".dll")), "The .NET host names the runtime only for a framework-dependent build.");
        File.WriteAllText(Path.Combine(root, "model.tla"), "---- MODULE model ----\n====\n");
        File.WriteAllText(Path.Combine(root, "model.cfg"), "\n");
        start.Environment["DOTNET_RUNTIME_ID"] = runtime;
        return StatechartOfflineProcess.Run(StatechartOfflineProcess.Start(root, "", ["statechart", "model.tla"], launcher: start));
    }
}
