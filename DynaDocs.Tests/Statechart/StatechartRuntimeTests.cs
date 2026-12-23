namespace DynaDocs.Tests.Statechart;

using System.Runtime.InteropServices;
using System.Text.Json;

[Trait("Job", "regression: DYD-2237 dydo statechart refused the .NET that Ubuntu packages")]
public class StatechartRuntimeTests
{
    [SkippableTheory]
    [InlineData("ubuntu.24.04")]
    [InlineData("ubuntu.26.04")]
    [InlineData("ubuntu.30.10")]
    public async Task ADotnetBuiltByUbuntu_PlansThePortableLinuxComponents(string release)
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
