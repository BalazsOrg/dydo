using System.Diagnostics;
using System.Security;
using System.Text.Json;
using Dytest.TestTags;

namespace Dydo.Analyzers.Tests;

public sealed class PackageTargetsTests
{
    private const string Values = "<IsPackable>true</IsPackable><PackageId>Acme.Widgets</PackageId>";

    [Theory]
    [Feature("dydo.analyzers"), EndToEndTest, Contract("the shipped targets read the IsPackable and PackageId a consumer sets, wherever it sets them")]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - the shipped targets read the IsPackable and PackageId a consumer sets, wherever it sets them")]
    [InlineData("Consumer.csproj")]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    public void The_analyzer_reads_the_values_the_consumer_sets(string setIn)
    {
        Assert.Equal(("true", "Acme.Widgets"), Evaluate(setIn));
    }

    [Fact]
    [Feature("dydo.analyzers"), EndToEndTest, Contract("a consumer that sets neither value publishes nothing, whatever the SDK defaults them to")]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - a consumer that sets neither value publishes nothing, whatever the SDK defaults them to")]
    public void The_analyzer_never_reads_the_sdk_defaults()
    {
        Assert.Equal((string.Empty, string.Empty), Evaluate(setIn: null));
    }

    private const string Replaced = "<CustomAfterDirectoryBuildTargets>$(MSBuildThisFileDirectory)Other.targets</CustomAfterDirectoryBuildTargets>";

    [Theory]
    [Feature("dydo.analyzers"), EndToEndTest, Contract("a consumer that replaces CustomAfterDirectoryBuildTargets still publishes what it sets and keeps")]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - a consumer that replaces CustomAfterDirectoryBuildTargets still publishes what it sets and keeps")]
    [InlineData("Consumer.csproj", Values, "", "true", "Acme.Widgets")]
    [InlineData("Directory.Build.targets", Values, "", "", "Acme.Widgets")]
    [InlineData("Consumer.csproj", "<PackageId>Consumer</PackageId>", "", "", "Consumer")]
    [InlineData("Consumer.csproj", Values, "<IsPackable>false</IsPackable>", "", "Acme.Widgets")]
    public void The_analyzer_reads_what_the_consumer_keeps_when_it_replaces_the_hook(
        string setIn, string values, string buildTargets, string isPackable, string packageId)
    {
        Assert.Equal((isPackable, packageId), Evaluate(setIn, buildTargets + Replaced, values));
    }

    [Theory]
    [Feature("dydo.analyzers"), EndToEndTest, Contract("with the hook replaced, nothing the consumer cleared or never set is published")]
    [Trait("Job", "contract: DYD-1609 acceptance 3 - with the hook replaced, nothing the consumer cleared or never set is published")]
    [InlineData("Consumer.csproj", "<IsPackable></IsPackable><PackageId></PackageId>")]
    [InlineData("Consumer.csproj", "<IsPackable>false</IsPackable><PackageId></PackageId>")]
    [InlineData(null, "")]
    public void The_analyzer_reads_no_sdk_default_when_the_consumer_replaces_the_hook(string? setIn, string cleared)
    {
        Assert.Equal((string.Empty, string.Empty), Evaluate(setIn, cleared + Replaced));
    }

    [Fact]
    [Feature("dydo.analyzers"), EndToEndTest, Trap("in a checkout whose path holds an &, the consumer's import was no XML and every one of these tests failed")]
    [Trait("Job", "trap: DYD-4977 - in a checkout whose path holds an &, the consumer's import was no XML and every one of these tests failed")]
    public void The_analyzer_is_read_from_a_folder_with_an_ampersand()
    {
        var folder = Directory.CreateTempSubdirectory("dydo-analyzers-R&D-");
        try
        {
            foreach (var targets in Directory.GetFiles(AppContext.BaseDirectory, "Dydo.Analyzers*.targets"))
            {
                File.Copy(targets, Path.Combine(folder.FullName, Path.GetFileName(targets)));
            }

            Assert.Equal(("true", "Acme.Widgets"), Evaluate("Consumer.csproj", shippedIn: folder.FullName));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static (string IsPackable, string PackageId) Evaluate(string? setIn, string buildTargets = "", string values = Values, string? shippedIn = null)
    {
        var root = Directory.CreateTempSubdirectory("dydo-analyzers-consumer-");
        try
        {
            var shipped = SecurityElement.Escape(Path.Combine(shippedIn ?? AppContext.BaseDirectory, "Dydo.Analyzers.targets"));
            Write(root, "Other.targets", string.Empty);
            Write(root, "Directory.Build.props", setIn == "Directory.Build.props" ? values : string.Empty);
            Write(root, "Directory.Build.targets", (setIn == "Directory.Build.targets" ? values : string.Empty) + buildTargets);
            Write(root, "Consumer.csproj", $"<TargetFramework>netstandard2.0</TargetFramework>{(setIn == "Consumer.csproj" ? values : string.Empty)}", "Sdk=\"Microsoft.NET.Sdk\"");
            Directory.CreateDirectory(Path.Combine(root.FullName, "obj"));
            File.WriteAllText(
                Path.Combine(root.FullName, "obj", "Consumer.csproj.nuget.g.targets"),
                $"<Project><Import Project=\"{shipped}\" /></Project>");
            using var properties = JsonDocument.Parse(MsBuild(root, "Consumer.csproj", "-t:DydoAnalyzersReadLate", "-getProperty:DydoAnalyzersIsPackable", "-getProperty:DydoAnalyzersPackageId"));
            var read = properties.RootElement.GetProperty("Properties");
            return (read.GetProperty("DydoAnalyzersIsPackable").GetString()!, read.GetProperty("DydoAnalyzersPackageId").GetString()!);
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
