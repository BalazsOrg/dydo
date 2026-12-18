namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The guard-routes L6 cases: a shell call sent to <c>dydo guard</c> as each host sends it, at the top
/// level or from a sub-agent (a call carrying <c>agent_id</c>, dydo/understand/guard-system-hook.md).
/// Off Windows a Codex shell call runs in the user's <c>SHELL</c>, so every case pins it to bash and
/// restores it; on Windows Codex runs PowerShell whatever it holds.
/// </summary>
public abstract class GuardRoutesL6CaseBase : GuardHookCaseBase, IAsyncLifetime
{
    protected const string SubAgent = "l6-sub-agent";

    /// <summary>Each lane a shell call reaches the guard by, as its host sends it.</summary>
    protected static readonly string[] ShellLanes =
        ["claude-bash", "claude-powershell", "codex-bash", "codex-shell", "codex-exec", "codex-argv"];

    private string? _savedShell;

    public new async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _savedShell = Environment.GetEnvironmentVariable("SHELL");
        Environment.SetEnvironmentVariable("SHELL", "/bin/bash");
    }

    public new async Task DisposeAsync()
    {
        Environment.SetEnvironmentVariable("SHELL", _savedShell);
        await base.DisposeAsync();
    }

    /// <summary>
    /// The call on <paramref name="lane"/>: Claude Code's Bash or PowerShell tool through the hook
    /// <c>dydo init</c> installs (<c>--host claude</c>), or Codex's Bash, <c>shell_command</c>,
    /// <c>exec</c> envelope or bare <c>local_shell</c> argv, each with a turn_id. A sub-agent's call
    /// carries <c>agent_id</c>; <paramref name="permissionMode"/> rides along when given.
    /// </summary>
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

    /// <summary>Crosses each lane with each command; a bare argv carries no shell syntax.</summary>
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
