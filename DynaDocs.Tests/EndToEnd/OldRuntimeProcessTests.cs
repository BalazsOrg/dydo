namespace DynaDocs.Tests.EndToEnd;

using System.Text.Json;
using System.Text.Json.Nodes;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("EndToEnd")]
public sealed class OldRuntimeProcessTests : IDisposable
{
    private static readonly string Runtimes = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, ".."));

    private static readonly string? Old = Directory.GetDirectories(Runtimes, "10.0.*").Select(folder => Path.GetFileName(folder)!)
        .Where(version => Version.TryParse(version, out _) && !NetworkGate.IsCurrent($".NET {version}")).MaxBy(Version.Parse);

    private readonly EndToEndFixture _fixture;
    private readonly EndToEndProject _project;

    public OldRuntimeProcessTests(EndToEndFixture fixture)
    {
        _fixture = fixture;
        _project = new EndToEndProject(fixture, "dydo-e2e-old-runtime-");
    }

    public static TheoryData<string, string[]> GuardCalls() => new()
    {
        { Hook("PreToolUse", "Read", new { file_path = "src/app.cs" }), ["guard", "--host", "claude"] },
        { Hook("PreToolUse", "Edit", new { file_path = "dydo/index.md" }), ["guard", "--host", "claude"] },
        { Hook("PreToolUse", "Bash", new { command = "git push --force origin main" }), ["guard"] },
        { Hook("PreToolUse", "Bash", new { command = "ls src" }), ["guard"] },
        { Hook("UserPromptSubmit", "Bash", new { command = "rm -rf /" }), ["guard"] },
        { Hook("PostToolUse", "Write", new { file_path = "src/app.cs" }), ["guard", "--post-write"] },
        { "{ not json", ["guard", "--host", "claude"] },
        { "", ["guard", "--command", "rm -rf /"] },
        { "", ["guard", "--action", "read", "--path", "src/app.cs"] },
    };

    public void Dispose() => _project.Dispose();

    [SkippableFact]
    [Feature("dydo.runtime"), EndToEndTest, Contract("dydo starts on an old .NET 10, warns on stderr and prints the same on stdout")]
    [Trait("Job", "contract: DYD-4953, dydo starts on an old .NET 10, warns on stderr and prints the same on stdout")]
    public void ItStartsAndWarns()
    {
        var current = _project.Run("", "version");
        UseOldRuntime();
        var old = _project.Run("", "version");

        Assert.Equal((0, ""), (current.ExitCode, current.Stderr));
        Assert.Equal((0, current.Stdout), (old.ExitCode, old.Stdout));
        Assert.StartsWith($"WARNING: .NET {Old} is not known to have the fix", old.Stderr);
        Assert.Contains("Install .NET runtime 10.0.16", old.Stderr);
    }

    [SkippableFact]
    [Feature("dydo.runtime"), EndToEndTest, Trap("the exemption named a command that does not exist, and the shell's completion call got the warning")]
    [Trait("Job", "trap: DYD-5098, the exemption named a command that does not exist, and the shell's completion call got the warning")]
    public void TheShellsCompletionCall_GetsNoWarning()
    {
        UseOldRuntime();

        var result = _project.Run("", "_complete", "1", "dydo", "ma");

        Assert.Equal((0, ""), (result.ExitCode, result.Stderr));
        Assert.Contains("map", result.Stdout.Split('\n').Select(line => line.Trim()));
    }

    [SkippableTheory]
    [Feature("dydo.runtime"), EndToEndTest, Contract("the guard answers on an old .NET byte for byte as on a current one")]
    [MemberData(nameof(GuardCalls))]
    [Trait("Job", "contract: DYD-4953, the guard answers on an old .NET byte for byte as on a current one")]
    public void TheGuardAnswersTheSame(string payload, string[] arguments)
    {
        var init = _project.Run("", "init", "none");
        Assert.True(init.ExitCode == 0, init.Stdout + init.Stderr);
        _project.Run(payload, arguments);

        var current = _project.Run(payload, arguments);
        UseOldRuntime();
        var old = _project.Run(payload, arguments);

        Assert.Equal(current, old);
    }

    [SkippableTheory]
    [Feature("dydo.runtime"), EndToEndTest, Contract("a command that uses the network refuses on an old .NET, by its name and with the cure")]
    [InlineData("map", "map", "--no-browser")]
    [InlineData("survey", "survey", "0f0f0f0f-0000-4000-8000-000000000000")]
    [InlineData("survey", "survey", "board", "0f0f0f0f-0000-4000-8000-000000000000")]
    [InlineData("usage", "usage")]
    [InlineData("merge", "merge", "1")]
    [InlineData("statechart resume", "statechart", "resume", "--request", "request.json")]
    [Trait("Job", "contract: DYD-4953, a command that uses the network refuses on an old .NET, by its name and with the cure")]
    public void ACommandThatUsesTheNetwork_RefusesByName(string command, params string[] arguments)
    {
        UseOldRuntime();
        _project.Variables["LINEAR_API_KEY"] = "lin_api_test";

        var result = _project.Run("", arguments);

        Assert.Equal((2, ""), (result.ExitCode, result.Stdout));
        var refusal = Assert.Single(result.Stderr.Split('\n'), line => line.StartsWith($"dydo {command}: nothing ran.", StringComparison.Ordinal));
        Assert.Contains("Install .NET runtime 10.0.16", refusal);
    }

    [SkippableFact]
    [Feature("dydo.runtime"), EndToEndTest, Contract("dydo-commands-utilities.md On an Older .NET, dydo usage --json says it in its error")]
    [Trait("Job", "contract: dydo-commands-utilities.md On an Older .NET, dydo usage --json says it in its error")]
    public void UsageAsJson_RefusesInItsJson()
    {
        UseOldRuntime();

        var result = _project.Run("", "usage", "--json");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("nothing ran. This command uses the network", JsonNode.Parse(result.Stdout)!["error"]!.GetValue<string>());
    }

    [SkippableFact]
    [Feature("dydo.runtime"), EndToEndTest, Contract("on an old .NET no door of the gate opens, whichever code calls it")]
    [Trait("Job", "contract: DYD-4953, on an old .NET no door of the gate opens, whichever code calls it")]
    public void NoDoorOfTheGateOpens()
    {
        UseOldRuntime();
        var settings = JsonNode.Parse(File.ReadAllText(Path.ChangeExtension(_fixture.DllPath, ".runtimeconfig.json")))!;
        settings["runtimeOptions"]!["configProperties"]!["System.StartupHookProvider.IsSupported"] = true;
        var copy = Path.Combine(_project.Folder, "dydo.runtimeconfig.json");
        File.WriteAllText(copy, settings.ToJsonString());
        _project.Launcher = [_project.Launcher[0], "exec", "--runtimeconfig", copy, "--depsfile", Path.ChangeExtension(_fixture.DllPath, ".deps.json")];
        _project.Variables["DOTNET_STARTUP_HOOKS"] = typeof(StartupHook).Assembly.Location;
        _project.Variables[StartupHook.DoorsVariable] = "1";

        var result = _project.Run("", "version");

        var doors = result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.True(doors.Length > 0, $"exit {result.ExitCode}\n{result.Stderr}");
        Assert.All(doors, door => Assert.Contains($" refused: nothing ran. This command uses the network, and .NET {Old} ", door));
    }

    private static string Hook(string name, string tool, object input) =>
        JsonSerializer.Serialize(new { session_id = "e2e-old-runtime", hook_event_name = name, tool_name = tool, tool_input = input });

    private void UseOldRuntime()
    {
        Skip.If(Old == null, $"{Runtimes} holds no .NET 10.0 older than 10.0.16");
        var root = Path.Combine(_project.Folder, "dotnet");
        var installed = Path.GetFullPath(Path.Combine(Runtimes, "..", ".."));
        var program = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        DirectoryLinks.Create(Path.Combine(root, "host"), Path.Combine(installed, "host"));
        DirectoryLinks.Create(Path.Combine(root, "shared", "Microsoft.NETCore.App", Old!), Path.Combine(Runtimes, Old!));
        File.Copy(Path.Combine(installed, program), Path.Combine(root, program));
        _project.Launcher = [Path.Combine(root, program)];
    }
}
