namespace DynaDocs.Tests.StackRecords;

using System.Diagnostics;
using System.Text.RegularExpressions;

/// <summary>
/// The .NET stack record documents one command that applies SA1201 through SA1204. These tests
/// build a project from the record's own settings and command, run it, and check what moved:
/// every safe move is applied, and a move that would reorder field, event or auto-property
/// initializers within the static or instance sequence is withheld with its diagnostic kept.
/// </summary>
[Trait("Job", "contract: DYD-3283 (the documented SA1201-SA1204 fix applies safe moves and withholds any that reorder initializers)")]
public partial class DotnetMemberOrderFixTests
{
    // A project may already set its own trait order; one without `kind` turns StyleCop's
    // initializer guard off, so the documented settings must restore it when copied below it.
    [Theory]
    [InlineData("")]
    [InlineData("stylecop.ordering.elementOrder = accessibility, constant, static, readonly")]
    public async Task DocumentedFix_AppliesSafeMoves_AndWithholdsInitializerReorders(string existingOrder)
    {
        var record = File.ReadAllText(RepositoryFiles.Locate("dydo", "reference", "stacks", "dotnet.md"))
            .ReplaceLineEndings("\n");
        var command = DocumentedCommand(record);
        var fixture = Path.Combine(Path.GetTempPath(), $"dydo-member-order-{Guid.NewGuid():N}");

        try
        {
            WriteFixture(fixture, record, existingOrder);

            var fix = await Run(fixture, command);
            Assert.True(fix.Exit == 0, fix.Output);
            var result = File.ReadAllText(Path.Combine(fixture, "Types.cs")).ReplaceLineEndings("\n");
            Assert.True(result.IndexOf("First = ", StringComparison.Ordinal) < result.IndexOf("Second = ", StringComparison.Ordinal),
                "StaticSequence's initializers were reordered:\n" + result);
            Assert.True(result.IndexOf("Second { get; } = ", StringComparison.Ordinal) < result.IndexOf("Third = ", StringComparison.Ordinal),
                "InstanceSequence's initializers were reordered:\n" + result);
            Assert.Equal(Fixed, result);

            var check = await Run(fixture, [.. command, "--verify-no-changes"]);
            var remaining = RemainingDiagnostic().Matches(check.Output).Select(match => match.Value)
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            Assert.True(check.Exit != 0, check.Output);
            Assert.Equal(["Types.cs(24,32): error SA1202", "Types.cs(35,5): error SA1201"], remaining);
        }
        finally
        {
            TestDirectory.Delete(fixture);
        }
    }

    private const string Original = """
        namespace Probe;

        using System;

        public class Safe
        {
            public void Run() { }

            private int count = 1;

            private void Helper() { }

            public static void Make() { }

            private const int Limit = 2;

            public int Count => count;
        }

        public class StaticSequence
        {
            private static readonly int First = Log("first");

            public static readonly int Second = Log("second");

            private static int Log(string name) => name.Length;
        }

        public class InstanceSequence
        {
            private readonly int first = Log("first");

            public int Second { get; } = Log("second");

            public event EventHandler? Third = Handler("third");

            private static int Log(string name) => name.Length;

            private static EventHandler? Handler(string name) => null;
        }

        public class AcrossSequences
        {
            private int instance = Log("instance");

            private static int shared = Log("static");

            private static int Log(string name) => name.Length;
        }

        """;

    // Safe gets all four rules applied. AcrossSequences moves a static initializer ahead of an
    // instance one, which runs in its own sequence. StaticSequence and InstanceSequence stay put.
    private const string Fixed = """
        namespace Probe;

        using System;

        public class Safe
        {
            private const int Limit = 2;

            private int count = 1;

            public int Count => count;

            public static void Make() { }

            public void Run() { }

            private void Helper() { }
        }

        public class StaticSequence
        {
            private static readonly int First = Log("first");

            public static readonly int Second = Log("second");

            private static int Log(string name) => name.Length;
        }

        public class InstanceSequence
        {
            private readonly int first = Log("first");

            public int Second { get; } = Log("second");

            public event EventHandler? Third = Handler("third");

            private static int Log(string name) => name.Length;

            private static EventHandler? Handler(string name) => null;
        }

        public class AcrossSequences
        {
            private static int shared = Log("static");

            private int instance = Log("instance");

            private static int Log(string name) => name.Length;
        }

        """;

    private static string[] DocumentedCommand(string record)
    {
        var line = record.Split('\n').Select(text => text.Trim())
            .Single(text => text.StartsWith("dotnet format analyzers ", StringComparison.Ordinal));
        return line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1..];
    }

    // The record's ordering settings and SA1201-SA1204 severities, copied below the project's
    // existing settings as the record says, so a later line overrides an earlier one.
    private static void WriteFixture(string directory, string record, string existingOrder)
    {
        Directory.CreateDirectory(directory);
        var settings = record.Split('\n').Select(text => text.Trim())
            .Where(text => text.StartsWith("stylecop.ordering.", StringComparison.Ordinal)
                || OrderingSeverity().IsMatch(text))
            .ToArray();
        Assert.Contains(settings, text => text.StartsWith("stylecop.ordering.memberKindOrder", StringComparison.Ordinal));
        Assert.Equal(4, settings.Count(text => OrderingSeverity().IsMatch(text)));

        File.WriteAllText(Path.Combine(directory, ".editorconfig"), string.Join("\n", ["root = true", "[*.cs]", existingOrder, .. settings, ""]));
        File.WriteAllText(Path.Combine(directory, "Directory.Build.props"), "<Project />\n");
        File.WriteAllText(Path.Combine(directory, "Probe.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="StyleCop.Analyzers" Version="{StyleCopVersion()}" PrivateAssets="all" />
              </ItemGroup>
            </Project>

            """);
        File.WriteAllText(Path.Combine(directory, "Types.cs"), Original);
    }

    // The StyleCop version this repository builds with, so the fixture restores from the same cache.
    private static string StyleCopVersion()
    {
        var props = File.ReadAllText(RepositoryFiles.Locate("Directory.Build.props"));
        return StyleCopReference().Match(props).Groups[1].Value;
    }

    private static Task<(int Exit, string Output)> Run(string directory, string[] arguments)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet");
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["UseSharedCompilation"] = "false";
        return Run(start, directory, arguments, TimeSpan.FromMinutes(5));
    }

    // The process boundary: a run past its limit has its whole tree stopped and its output drained
    // before the caller's cleanup deletes the folder it works in.
    internal static async Task<(int Exit, string Output)> Run(ProcessStartInfo start, string directory, string[] arguments, TimeSpan limit)
    {
        start.WorkingDirectory = directory;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(limit);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            // Stop the formatter and its MSBuild children before cleanup deletes their folder.
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw new TimeoutException($"{Path.GetFileName(start.FileName)} {string.Join(' ', arguments)} ran past {limit}:\n{await output}{await error}");
        }

        return (process.ExitCode, await output + await error);
    }

    [GeneratedRegex(@"^dotnet_diagnostic\.SA120[1-4]\.severity = error$")]
    private static partial Regex OrderingSeverity();

    [GeneratedRegex("""Include="StyleCop\.Analyzers" Version="([^"]+)" """)]
    private static partial Regex StyleCopReference();

    [GeneratedRegex(@"Types\.cs\(\d+,\d+\): error SA\d{4}")]
    private static partial Regex RemainingDiagnostic();
}
