using System.Diagnostics;
using System.Text.Json;

namespace Dydo.Analyzers.Tests;

public sealed class PackageTargetsTests
{
    private const string Values = "<IsPackable>true</IsPackable><PackageId>Acme.Widgets</PackageId>";

    [Theory]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - the shipped targets read the IsPackable and PackageId a consumer sets, wherever it sets them")]
    [InlineData("Consumer.csproj")]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    public void The_analyzer_reads_the_values_the_consumer_sets(string setIn)
    {
        Assert.Equal(("true", "Acme.Widgets"), Evaluate(setIn));
    }

    [Fact]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - a consumer that sets neither value publishes nothing, whatever the SDK defaults them to")]
    public void The_analyzer_never_reads_the_sdk_defaults()
    {
        Assert.Equal((string.Empty, string.Empty), Evaluate(setIn: null));
    }

    [Fact]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - a consumer that assigns CustomAfterDirectoryBuildTargets still publishes what its project sets")]
    public void The_analyzer_reads_the_project_values_when_the_consumer_replaces_the_hook()
    {
        const string replaced = "<CustomAfterDirectoryBuildTargets>$(MSBuildThisFileDirectory)Other.targets</CustomAfterDirectoryBuildTargets>";
        Assert.Equal(("true", "Acme.Widgets"), Evaluate("Consumer.csproj", replaced));
    }

    private static (string IsPackable, string PackageId) Evaluate(string? setIn, string buildTargets = "")
    {
        var root = Directory.CreateTempSubdirectory("dydo-analyzers-consumer-");
        try
        {
            var shipped = Path.Combine(AppContext.BaseDirectory, "Dydo.Analyzers.targets");
            Write(root, "Other.targets", string.Empty);
            Write(root, "Directory.Build.props", setIn == "Directory.Build.props" ? Values : string.Empty);
            Write(root, "Directory.Build.targets", (setIn == "Directory.Build.targets" ? Values : string.Empty) + buildTargets);
            Write(root, "Consumer.csproj", $"<TargetFramework>netstandard2.0</TargetFramework>{(setIn == "Consumer.csproj" ? Values : string.Empty)}", "Sdk=\"Microsoft.NET.Sdk\"");
            Directory.CreateDirectory(Path.Combine(root.FullName, "obj"));
            File.WriteAllText(
                Path.Combine(root.FullName, "obj", "Consumer.csproj.nuget.g.targets"),
                $"<Project><Import Project=\"{shipped}\" /></Project>");
            using var properties = JsonDocument.Parse(MsBuild(root, "Consumer.csproj", "-getProperty:DydoAnalyzersIsPackable", "-getProperty:DydoAnalyzersPackageId"));
            var values = properties.RootElement.GetProperty("Properties");
            return (values.GetProperty("DydoAnalyzersIsPackable").GetString()!, values.GetProperty("DydoAnalyzersPackageId").GetString()!);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static void Write(DirectoryInfo root, string name, string properties, string attributes = "") =>
        File.WriteAllText(Path.Combine(root.FullName, name), $"<Project {attributes}><PropertyGroup>{properties}</PropertyGroup></Project>");

    private static string MsBuild(DirectoryInfo root, params string[] arguments)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = root.FullName,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            Environment = { ["MSBUILDDISABLENODEREUSE"] = "1", ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0" },
        };
        start.ArgumentList.Add("msbuild");
        start.ArgumentList.Add("-nologo");
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"dotnet msbuild exited {process.ExitCode}: {output}{error.Result}");
        return output;
    }
}
