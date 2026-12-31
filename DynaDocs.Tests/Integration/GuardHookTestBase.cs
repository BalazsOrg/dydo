namespace DynaDocs.Tests.Integration;

using System.Text.Json;
using DynaDocs.Services;

public abstract class GuardHookTestBase : IntegrationTestBase
{
    protected static readonly string[] EveryLane = ["Bash", "PowerShell", ""];

    protected static readonly string[] BashLanes = ["Bash", ""];

    protected static readonly string[] PowerShellLanes = ["PowerShell", ""];

    protected const string ClaudeBashLane = "Claude Bash";

    protected GuardHookTestBase()
    {
    }

    protected GuardHookTestBase(string parent) : base(parent)
    {
    }

    protected static string ShellJson(string toolName, string command) =>
        JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["session_id"] = TestSessionId,
            ["tool_name"] = toolName,
            ["tool_input"] = new Dictionary<string, string> { ["command"] = command },
        });

    protected static string FileToolJson(string toolName, string path, string? agentId = null)
    {
        var payload = new Dictionary<string, object>
        {
            ["session_id"] = TestSessionId,
            ["tool_name"] = toolName,
            ["tool_input"] = new Dictionary<string, string> { ["file_path"] = path, ["content"] = "x" },
        };
        if (agentId != null) payload["agent_id"] = agentId;
        return JsonSerializer.Serialize(payload);
    }

    protected Task<CommandResult> ShellAsync(string lane, string command) => lane switch
    {
        "" => GuardWithStdinAsync("", "--command", command),
        ClaudeBashLane => GuardWithStdinAsync(ShellJson("Bash", command), "--host", ClaudeGuardWiring.Host),
        _ => GuardWithStdinAsync(ShellJson(lane, command)),
    };

    protected static bool IsRefused(string lane, CommandResult result) =>
        lane == "" ? result.ExitCode == 2 : result.ExitCode == 0 && result.Stdout.Contains("\"deny\"");

    protected static void AssertRefused(string lane, CommandResult result)
    {
        if (lane == "") result.AssertExitCode(2);
        else result.AssertPreToolUseDenied();
    }

    protected static void AssertAllowed(string lane, CommandResult result)
    {
        if (lane == "") result.AssertSuccess();
        else result.AssertPreToolUseAllowed();
    }

    protected async Task AssertRefusedOnEveryAttempt(string lane, string command)
    {
        for (var attempt = 0; attempt < 2; attempt++)
            AssertRefused(lane, await ShellAsync(lane, command));
    }

    protected static TheoryData<string, string> InLanes(IEnumerable<string> lanes, params string[] commands)
    {
        var data = new TheoryData<string, string>();
        foreach (var lane in lanes)
            foreach (var command in commands)
                if (lane != "" || !command.StartsWith('@'))
                    data.Add(lane, command);
        return data;
    }

    protected static TheoryData<string, string> Join(params TheoryData<string, string>[] tables)
    {
        var data = new TheoryData<string, string>();
        foreach (var table in tables)
            foreach (var row in table)
                data.Add((string)row[0], (string)row[1]);
        return data;
    }
}
