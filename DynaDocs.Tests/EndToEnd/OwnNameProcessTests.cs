namespace DynaDocs.Tests.EndToEnd;

using System.Text.Json;

/// <summary>
/// A call whose first word is dydo's own name, or a path to it, through the hook and the built CLI together
/// (DYD-4705). The hook judges the words after dydo; System.CommandLine drops such a first word, so the program
/// used to run a command the hook had not judged. The name comes from the running program, so only a process shows it.
/// </summary>
[Collection("EndToEnd")]
public sealed class OwnNameProcessTests : IDisposable
{
    private readonly EndToEndProject _project;

    // xUnit disposes no instance whose constructor threw, so a failed setup cleans up after itself.
    public OwnNameProcessTests(EndToEndFixture fixture)
    {
        _project = new EndToEndProject(fixture, "dydo-e2e-own-name-");
        try
        {
            var init = _project.Run("", "init", "none");
            Assert.True(init.ExitCode == 0, $"dydo init exited {init.ExitCode}\n{init.Stdout}\n{init.Stderr}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose() => _project.Dispose();

    // No row can write a mode: "maybe" is no value, and the store may lie outside the scratch home.
    [Theory]
    [Trait("Job", "trap: DYD-4705 the hook let `dydo dydo guard lift` and `dydo dydo mode set` pass, and the program ran them, as it did `dydo dydo init` and `dydo dydo code-check`; DYD-4616 `dydo dydo statechart resume` did nothing and exited 0")]
    [InlineData("claude", null, "guard lift 5")]
    [InlineData("codex", null, "guard lift 5")]
    [InlineData("claude", null, "mode set overnight maybe")]
    [InlineData("codex", null, "mode set overnight maybe")]
    [InlineData("claude", "sub-1", "init claude")]
    [InlineData("codex", "sub-1", "init claude")]
    [InlineData("claude", null, "code-check")]
    [InlineData("claude", null, "statechart resume --request request.json")]
    public void ACallThatStartsWithDydosOwnName_RunsNothing(string lane, string? subAgent, string command)
    {
        foreach (var own in new[] { "dydo", "./dydo", $"{_project.Folder.Replace('\\', '/')}/dydo" })
        {
            var hook = Hook(lane, subAgent, $"dydo {own} {command}");
            var run = _project.Run("", [own, .. command.Split(' ')]);

            var seen = $"dydo {own} {command}: the hook {(hook == "" ? "let it pass" : "refused it")}; the program exited {run.ExitCode}\n{run.Stdout}{run.Stderr}";
            Assert.True(subAgent == null || hook.Contains("Sub-agents may run only"), seen);
            Assert.True(run is { ExitCode: 2, Stdout: "" } && run.Stderr.Contains("nothing ran"), seen);
            Assert.True(Hook(lane, null, null).Contains("Path is protected"), $"the protected tier is open after {seen}");
        }
    }

    // The post-write hook is parsed with guard as the root, so there the dropped word is guard.
    [Theory]
    [Trait("Job", "trap: DYD-4705 with --post-write the program dropped a second guard and ran what followed")]
    [InlineData("guard")]
    [InlineData("./guard")]
    public void APostWriteCallThatRepeatsGuard_RunsNothing(string own)
    {
        var run = _project.Run("", "guard", own, "--post-write");

        Assert.True(run is { ExitCode: 2, Stdout: "" } && run.Stderr.Contains("nothing ran"),
            $"dydo guard {own} --post-write exited {run.ExitCode}\n{run.Stdout}{run.Stderr}");
    }

    [Theory]
    [Trait("Job", "trap: DYD-4705 (twin) dydo named anywhere but in the first word is an ordinary argument")]
    [InlineData("check dydo")]
    [InlineData("fix dydo/guides")]
    [InlineData("--help")]
    public void ACallThatNamesDydoLater_RunsAsBefore(string command)
    {
        var run = _project.Run("", command.Split(' '));

        Assert.True(run is { ExitCode: 0, Stderr: "" }, $"dydo {command} exited {run.ExitCode}\n{run.Stdout}{run.Stderr}");
    }

    /// <summary>What the hook says of a shell command, or of a write to dydo.json when there is none; empty when it lets the call pass.</summary>
    private string Hook(string lane, string? subAgent, string? command)
    {
        var claude = lane == "claude";
        var shell = claude ? "Bash" : "shell_command";
        var payload = new Dictionary<string, object?>
        {
            ["session_id"] = "e2e-own-name",
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = command == null ? "Write" : shell,
            ["tool_input"] = command == null ? new { file_path = "dydo.json", content = "{}" } : new { command },
        };
        if (!claude) payload["turn_id"] = "turn-1";
        if (subAgent != null) payload["agent_id"] = subAgent;

        string[] host = claude ? ["guard", "--host", "claude"] : ["guard"];
        var result = _project.Run(JsonSerializer.Serialize(payload), host);
        Assert.True(result.ExitCode == 0, $"the hook exited {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        return result.Stdout;
    }
}
