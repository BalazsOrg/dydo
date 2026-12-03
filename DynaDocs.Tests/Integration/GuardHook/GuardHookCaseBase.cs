namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// The guard hook as a host meets it: a PreToolUse payload on stdin, the answer read from the exit
/// code, stdout and stderr (dydo/understand/guard-system-hook.md). Each case starts from a fresh
/// <c>dydo init</c> project in its own temp directory.
/// </summary>
public abstract class GuardHookCaseBase : GuardHookTestBase
{
    protected const string ProtectedRefusal = "BLOCKED: Path is protected";
    protected const string OffLimitsRefusal = "BLOCKED: Path is off-limits";

    /// <summary>A hook payload as Claude Code or Codex sends it. A Codex call carries a turn_id.</summary>
    protected static string Hook(string toolName, object toolInput, string? agentId = null, string? cwd = null,
        bool codex = false, string? sessionId = TestSessionId, string? hookEvent = "PreToolUse")
    {
        var payload = new Dictionary<string, object?> { ["session_id"] = sessionId, ["tool_name"] = toolName, ["tool_input"] = toolInput };
        if (hookEvent != null) payload["hook_event_name"] = hookEvent;
        if (agentId != null) payload["agent_id"] = agentId;
        if (cwd != null) payload["cwd"] = cwd;
        if (codex) payload["turn_id"] = "turn-1";
        return JsonSerializer.Serialize(payload);
    }

    protected static string Bash(string command, string? agentId = null, string? sessionId = TestSessionId) =>
        Hook("Bash", new { command }, agentId, sessionId: sessionId);

    protected static string FileTool(string toolName, string path, string? agentId = null) =>
        Hook(toolName, new Dictionary<string, string> { ["file_path"] = path, ["content"] = "x" }, agentId);

    /// <summary>Codex's real apply_patch payload: the whole patch in tool_input.command, no file_path.</summary>
    protected static string ApplyPatch(string? cwd, string? agentId, params string[] body) =>
        ApplyPatchWith("\n", cwd, agentId, body);

    /// <summary>The same payload with every patch line ended by <paramref name="newline"/>: "\r\n" on Windows.</summary>
    protected static string ApplyPatchWith(string newline, string? cwd, string? agentId, params string[] body) =>
        Hook("apply_patch", new { command = string.Join(newline, ["*** Begin Patch", .. body, "*** End Patch"]) + newline },
            agentId, cwd, codex: true);

    /// <summary>Appends nudges to the dydo.json init wrote, so the shipped ones stay in force.</summary>
    protected void AddNudges(params (string Pattern, string Message, string Severity, string? Match)[] nudges)
    {
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        var list = config["nudges"] as JsonArray ?? [];
        foreach (var (pattern, message, severity, match) in nudges)
        {
            var nudge = new JsonObject { ["pattern"] = pattern, ["message"] = message, ["severity"] = severity };
            if (match != null) nudge["match"] = match;
            list.Add(nudge);
        }
        config["nudges"] = list;
        WriteFile("dydo.json", config.ToJsonString());
    }

    /// <summary>Removes every nudge whose pattern is <paramref name="pattern"/> from dydo.json.</summary>
    protected void RemoveNudge(string pattern)
    {
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        var list = (JsonArray)config["nudges"]!;
        foreach (var nudge in list.Where(n => (string?)n!["pattern"] == pattern).ToList())
            list.Remove(nudge);
        WriteFile("dydo.json", config.ToJsonString());
    }

    /// <summary>"deny" or "allow", as a host reads the answer; anything else fails the case.</summary>
    protected static string Decision(CommandResult result)
    {
        if (result.IsPreToolUseAllowed) return "allow";
        result.AssertPreToolUseDenied();
        return "deny";
    }
}
