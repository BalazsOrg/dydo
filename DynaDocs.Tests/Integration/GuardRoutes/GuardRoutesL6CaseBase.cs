namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using DynaDocs.Tests.Integration.GuardHook;

public abstract class GuardRoutesL6CaseBase : GuardHookCaseBase
{
    protected const string SubAgent = "l6-sub-agent";

    protected static readonly string[] ShellLanes =
        ["claude-bash", "claude-powershell", "codex-bash", "codex-shell", "codex-exec", "codex-argv"];

    protected Task<CommandResult> Shell(string lane, string command, string? agentId = null, string? permissionMode = null,
        string? agentType = null)
    {
        var (tool, input, claude) = lane switch
        {
            "claude-bash" => ("Bash", (object)new { command }, true),
            "claude-powershell" => ("PowerShell", new { command }, true),
            "codex-bash" => ("Bash", new { command }, false),
            "codex-shell" => ("shell_command", new { command }, false),
            "codex-exec" => ("exec", new { command = new[] { "bash", "-lc", command } }, false),
            "codex-argv" => ("local_shell", new { command = command.Split(' ') }, false),
            _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, null),
        };
        var payload = new Dictionary<string, object?>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = tool,
            ["tool_input"] = input,
        };
        if (agentId != null) payload["agent_id"] = agentId;
        agentType ??= agentId == null ? null : "general-purpose";
        if (agentType != null) payload["agent_type"] = agentType;
        if (!claude) payload["turn_id"] = "turn-1";
        if (permissionMode != null) payload["permission_mode"] = permissionMode;
        var json = JsonSerializer.Serialize(payload);
        return claude ? GuardWithStdinAsync(json, "--host", "claude") : GuardWithStdinAsync(json);
    }

    protected static TheoryData<string, string> Cross(IEnumerable<string> lanes, params string[] commands)
    {
        var data = new TheoryData<string, string>();
        foreach (var lane in lanes)
            foreach (var command in commands)
                if (lane != "codex-argv" || !command.Any(c => ";&|$`\"'\\\n(){}<>".Contains(c)))
                    data.Add(lane, command);
        return data;
    }
}
