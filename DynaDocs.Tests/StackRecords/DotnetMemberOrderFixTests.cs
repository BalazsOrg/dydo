namespace DynaDocs.Tests.StackRecords;

using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Integration.GuardHook;

public sealed class DotnetMemberOrderFixTests
{
    [Fact]
    [Trait("Job", "contract: dotnet.md StyleCop.Analyzers, DYD-3283 and DYD-5222, apply safe moves, leave unsafe diagnostics and keep a layout")]
    public Task AdoptingTheRecordFixesOnlyMovableMembers() => CheckProject("");

    [Fact]
    [Trait("Job", "trap: DYD-3286, a prior trait order without kind disabled initializer protection")]
    public Task RecordOverridesAnExistingUnsafeTraitOrder() =>
        CheckProject("stylecop.ordering.elementOrder = accessibility, constant, static, readonly");

    private static async Task CheckProject(string existing)
    {
        var root = FixtureRoot.CreateFolder("member-order-");
        try
        {
            var record = File.ReadAllText(RepositoryFiles.Locate("dydo", "reference", "stacks", "dotnet.md"));
            Assert.Equal(record, File.ReadAllText(RepositoryFiles.Locate("Scaffold", "dydo", "reference", "stacks", "dotnet.md")));
            var command = record.ReplaceLineEndings("\n").Split('\n')
                .Single(line => line.StartsWith("dotnet format analyzers ", StringComparison.Ordinal));
            WriteProject(root, record, existing);
            var examples = existing.Length == 0 ? Examples : Examples.Where(e => e.Name == "Sequence").ToArray();
            foreach (var (name, before, _, _) in examples)
                File.WriteAllText(Path.Combine(root, name + ".cs"), Source(name, before));
            var layout = Path.Combine(root, "Layout.cs");
            var kept = string.Join('\n', record.ReplaceLineEndings("\n").Split('\n')
                .Where(line => line.StartsWith("#pragma warning disable SA120", StringComparison.Ordinal))
                .Append("public struct Layout\n{\n    private byte tag;\n    public int Length;\n}\n"));
            File.WriteAllText(layout, kept);

            var arguments = command.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1..];
            var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
            var fix = await Run(root, host, arguments, TimeSpan.FromMinutes(5));
            Assert.True(fix.Exit == 0, $"Expected a successful fix, exit {fix.Exit}: {fix.Output}");
            Assert.All(examples, example =>
            {
                var actual = File.ReadAllText(Path.Combine(root, example.Name + ".cs")).ReplaceLineEndings("\n");
                Assert.Equal(Source(example.Name, example.After), actual);
            });
            Assert.Equal(kept, File.ReadAllText(layout).ReplaceLineEndings("\n"));

            var verify = await Run(root, host, [.. arguments, "--verify-no-changes"], TimeSpan.FromMinutes(5));
            Assert.True(verify.Exit != 0, $"Expected withheld diagnostics, got exit 0: {verify.Output}");
            var remaining = Regex.Matches(verify.Output, @"(\w+)\.cs\(\d+,\d+\): error (SA120[1-4])")
                .Select(m => $"{m.Groups[1].Value} {m.Groups[2].Value}").Distinct().Order().ToArray();
            var expected = examples.Where(e => e.Diagnostic != null).Select(e => $"{e.Name} {e.Diagnostic}").Order();
            Assert.True(expected.SequenceEqual(remaining), $"Expected {string.Join(", ", expected)}, saw {verify.Output}");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static readonly (string Name, string Before, string After, string? Diagnostic)[] Examples =
    [
        ("Kind", "public void Save() { }|private int count;", "private int count;|public void Save() { }", null),
        ("Access", "private void Write() { }|public void Save() { }", "public void Save() { }|private void Write() { }", null),
        ("Constant", "public int value;|public const int Max = 4;", "public const int Max = 4;|public int value;", null),
        ("Static", "public void Save() { }|public static void Reset() { }",
            "public static void Reset() { }|public void Save() { }", null),
        ("Independent", "private int instance = 1;|private static int shared = 2;",
            "private static int shared = 2;|private int instance = 1;", null),
        ("Instance", Instance, Instance, "SA1201"),
        ("Sequence", "private static int first = 1;|public static int second = 2;|private void Save() { }|public void Read() { }",
            "private static int first = 1;|public static int second = 2;|public void Read() { }|private void Save() { }", "SA1202"),
        ("Property", "public int First { get; } = 1;|public int second = 2;",
            "public int First { get; } = 1;|public int second = 2;", "SA1201"),
        ("Event", "public static event System.Action First = delegate { };|public static int second = 2;",
            "public static event System.Action First = delegate { };|public static int second = 2;", "SA1201"),
        ("Region", "private void Write() { }|#region API|public void Read() { }|#endregion",
            "private void Write() { }|#region API|public void Read() { }|#endregion", "SA1202"),
        ("Directive", "private void Write() { }|#if true|public void Read() { }|#endif",
            "private void Write() { }|#if true|public void Read() { }|#endif", "SA1202"),
    ];

    private const string Instance = "private readonly int first = Log(1);|public int Second { get; } = Log(2);" +
        "|public event System.EventHandler Third = Handler(3);|private static int Log(int n) => n;" +
        "|private static System.EventHandler Handler(int n) => delegate { };";

    private static string Source(string name, string members) =>
        $"public class {name}\n{{\n    {members.Replace("|", "\n    ", StringComparison.Ordinal)}\n}}\n";

    private static void WriteProject(string root, string record, string existing)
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
            .Where(line => line.StartsWith("stylecop.ordering.", StringComparison.Ordinal)
                || line.StartsWith("dotnet_diagnostic.SA120", StringComparison.Ordinal)
                || line.StartsWith("dotnet_analyzer_diagnostic.category-StyleCop.", StringComparison.Ordinal));
        File.WriteAllLines(Path.Combine(root, ".editorconfig"), ["root = true", "[*.cs]", existing, .. settings]);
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
