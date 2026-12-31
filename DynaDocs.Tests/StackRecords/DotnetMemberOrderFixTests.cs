namespace DynaDocs.Tests.StackRecords;

using System.Diagnostics;
using System.Xml.Linq;
using Integration.GuardHook;
using Dytest.TestTags;

public sealed class DotnetMemberOrderFixTests
{
    [Fact]
    [Feature("dydo.assurance"), EndToEndTest, Contract("dotnet.md StyleCop.Analyzers, the order checks report and the page's dotnet format moves no member")]
    [Trait("Job", "contract: dotnet.md StyleCop.Analyzers, DYD-5222 and DYD-5249, the order checks report and the page's dotnet format moves no member")]
    public async Task TheRecordReportsMemberOrder_AndItsFormatCommandLeavesItAlone()
    {
        var root = FixtureRoot.CreateFolder("member-order-");
        try
        {
            var record = File.ReadAllText(RepositoryFiles.Locate("dydo", "reference", "stacks", "dotnet.md"));
            Assert.Equal(record, File.ReadAllText(RepositoryFiles.Locate("Scaffold", "dydo", "reference", "stacks", "dotnet.md")));
            var command = record.ReplaceLineEndings("\n").Split('\n')
                .Single(line => line.StartsWith("dotnet format ", StringComparison.Ordinal));
            WriteProject(root, record);
            foreach (var (name, _, source) in Types)
                File.WriteAllText(Path.Combine(root, name + ".cs"), source);

            var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
            var format = await Run(root, host, command.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1..], TimeSpan.FromMinutes(5));

            Assert.True(format.Exit == 0, $"Expected a successful format, exit {format.Exit}: {format.Output}");
            Assert.All(Types, type => Assert.Equal(type.Source, File.ReadAllText(Path.Combine(root, type.Name + ".cs")).ReplaceLineEndings("\n")));
            var build = await Run(root, host, ["build", "--no-restore"], TimeSpan.FromMinutes(5));
            Assert.All(Types, type => Assert.Matches($@"{type.Name}\.cs\(\d+,\d+\): error {type.Check}", build.Output));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static readonly (string Name, string Check, string Source)[] Types =
    [
        ("Receipt", "SA1201", "public record Receipt\n{\n    public int Amount { get; init; }\n    public int Code;\n}\n"),
        ("Header", "SA1202", "public struct Header\n{\n    private byte tag;\n    public int Length;\n}\n"),
        ("Limits", "SA1203", "public class Limits\n{\n    public int Used;\n    public const int Max = 4;\n}\n"),
        ("Counter", "SA1204", "public class Counter\n{\n    public int Mine = 1;\n    public static int All = 2;\n}\n"),
    ];

    private static void WriteProject(string root, string record)
    {
        var version = XDocument.Load(RepositoryFiles.Locate("Directory.Build.props")).Descendants("PackageReference")
            .Single(p => p.Attribute("Include")?.Value == "StyleCop.Analyzers").Attribute("Version")!.Value;
        File.WriteAllText(Path.Combine(root, "Probe.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><PackageReference Include="StyleCop.Analyzers" Version="{version}" PrivateAssets="all" /></ItemGroup>
            </Project>
            """);
        foreach (var file in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props" })
            File.WriteAllText(Path.Combine(root, file), "<Project />");
        File.WriteAllText(Path.Combine(root, "NuGet.Config"), """
            <configuration>
              <packageSources><clear/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources>
            </configuration>
            """);
        var settings = record.Split('\n').Select(line => line.Trim())
            .Where(line => line.StartsWith("dotnet_diagnostic.SA120", StringComparison.Ordinal)
                || line.StartsWith("dotnet_analyzer_diagnostic.category-StyleCop.", StringComparison.Ordinal));
        File.WriteAllLines(Path.Combine(root, ".editorconfig"), ["root = true", "[*.cs]", .. settings]);
    }

    internal static async Task<(int Exit, string Output)> Run(string root, string executable, string[] arguments, TimeSpan limit)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        start.Environment.Clear();
        foreach (var name in new[] { "PATH", "SystemRoot", "DOTNET_ROOT", "ProgramFiles", "ProgramFiles(x86)" })
            if (Environment.GetEnvironmentVariable(name) is { } value)
                start.Environment[name] = value;
        foreach (var name in new[] { "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA", "TMP", "TEMP", "TMPDIR", "DOTNET_CLI_HOME" })
            start.Environment[name] = root;
        start.Environment["NUGET_PACKAGES"] = Path.Combine(root, ".packages");
        start.Environment["NUGET_HTTP_CACHE_PATH"] = Path.Combine(root, ".http");
        start.Environment["NUGET_SCRATCH"] = Path.Combine(root, ".scratch");
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["UseSharedCompilation"] = "false";
        using var child = Process.Start(start)!;
        var stdout = child.StandardOutput.ReadToEndAsync();
        var stderr = child.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(limit);
        try
        {
            await child.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            if (!child.HasExited)
                child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync();
            throw new TimeoutException($"{executable} exceeded {limit}\n{await stdout}\n{await stderr}");
        }
        return (child.ExitCode, $"{await stdout}\n{await stderr}");
    }
}
