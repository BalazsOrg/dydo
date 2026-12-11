namespace DynaDocs.Services.GuardClient;

using System.Text;
using System.Text.Json;

/// <summary>
/// Makes a fallback loud (DR 075 §8): a notice for the agent and a <c>systemMessage</c> for the user, merged into the
/// guard's own answer so the host still reads exactly one JSON object. Claude Code and Codex both read a top-level
/// <c>systemMessage</c> on PreToolUse and PostToolUse and show it to the user. The agent reads a deny's
/// <c>permissionDecisionReason</c>, and any other answer's <c>additionalContext</c>. A refusal stays a refusal: only text
/// is added. An answer no host reads as JSON, a nonzero exit or a call that is not a hook's, gets the notice on stderr.
/// A call the guard could not run, or may already have run, is refused in the same shapes.
/// </summary>
public static class GuardFallbackNotice
{
    private const int DydoToolErrorExitCode = 2;

    public static GuardAnswer Apply(GuardAnswer answer, GuardCall call, GuardFallbackReason reason, string? unlogged)
    {
        var agent = $"NOTICE: dydo guard fell back: its daemon could not answer ({reason}), so dydo ran the full guard for this call itself. The answer is the guard's own.";
        var hookEvent = HookEventOf(call);
        var merged = answer.ExitCode == 0 && hookEvent != null ? Merge(answer.Stdout, hookEvent, agent, UserMessage(reason, unlogged)) : null;
        return merged == null ? answer with { Stderr = WithLine(answer.Stderr, agent) } : answer with { Stdout = merged };
    }

    /// <summary>
    /// The answer when the guard could not run at all: the call is refused wherever a refusal is possible, and a
    /// PostToolUse call, already run, hears that its post-write checks did not run.
    /// </summary>
    public static GuardAnswer Refuse(GuardCall call, GuardFallbackReason reason, string why, string? unlogged) => Refused(call,
        $"BLOCKED: dydo guard could not check this call: its daemon could not answer ({reason}), and running the full guard itself failed: {why}",
        $"NOTICE: dydo guard could not run the post-write checks of this call: its daemon could not answer ({reason}), and running them itself failed: {why}",
        $"dydo guard could not run, so it refused the call: {why}. Its daemon could not answer ({reason})." + Counted(unlogged),
        $"dydo guard could not run the post-write checks of a call: {why}. Its daemon could not answer ({reason})." + Counted(unlogged));

    /// <summary>
    /// The answer when the daemon was sent the call and its end is unknown: the guard may have run it, so it is not run
    /// again. The call is refused wherever a refusal is possible, for the agent to retry; a PostToolUse call hears that
    /// its post-write checks may not have finished.
    /// </summary>
    public static GuardAnswer RefuseUncertain(GuardCall call, GuardFallbackReason reason, string? unlogged) => Refused(call,
        $"BLOCKED: dydo guard cannot tell whether its daemon checked this call ({reason}), and it checks no call twice. Retry the call.",
        $"NOTICE: dydo guard cannot tell whether its daemon finished the post-write checks of this call ({reason}). Any notice they had for you is lost; they were not run twice.",
        $"dydo guard refused a call it cannot tell its daemon checked ({reason}); the agent can retry it." + Counted(unlogged),
        $"dydo guard cannot tell whether its daemon finished the post-write checks of a call ({reason})." + Counted(unlogged));

    private static GuardAnswer Refused(GuardCall call, string blocked, string missed, string userBlocked, string userMissed) =>
        HookEventOf(call) switch
        {
            "PreToolUse" => new(0, Object("PreToolUse", "permissionDecision", "deny", "permissionDecisionReason", blocked, userBlocked), blocked + Environment.NewLine),
            "PostToolUse" => new(0, Object("PostToolUse", null, null, "additionalContext", missed, userMissed), missed + Environment.NewLine),
            _ => new(DydoToolErrorExitCode, "", blocked + Environment.NewLine),
        };

    private static string UserMessage(GuardFallbackReason reason, string? unlogged) =>
        $"dydo guard fell back to running the full guard itself ({reason}); its answer stands." + Counted(unlogged);

    private static string Counted(string? unlogged) =>
        unlogged == null ? " dydo check counts these." : $" dydo check counts these, but this one could not be logged: {unlogged}";

    private static string? HookEventOf(GuardCall call)
    {
        if (call.Argv.Contains("--post-write"))
            return "PostToolUse";
        try
        {
            using var payload = JsonDocument.Parse(call.Stdin);
            if (payload.RootElement.ValueKind != JsonValueKind.Object)
                return null;
            if (!payload.RootElement.TryGetProperty("hook_event_name", out var name))
                return "PreToolUse";
            return name.ValueKind == JsonValueKind.String && name.GetString() is "PreToolUse" or "PostToolUse" ? name.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Merge(string stdout, string hookEvent, string agent, string user)
    {
        if (string.IsNullOrWhiteSpace(stdout))
            return Object(hookEvent, null, null, "additionalContext", agent, user);
        try
        {
            using var answer = JsonDocument.Parse(stdout);
            return answer.RootElement.ValueKind == JsonValueKind.Object ? Write(json => AddTo(json, answer.RootElement, hookEvent, agent, user)) : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static void AddTo(Utf8JsonWriter json, JsonElement answer, string hookEvent, string agent, string user)
    {
        JsonElement? specific = null;
        string? message = null;
        foreach (var property in answer.EnumerateObject())
        {
            if (property.NameEquals("hookSpecificOutput"))
                specific = property.Value.ValueKind == JsonValueKind.Object ? property.Value : throw new InvalidOperationException("hookSpecificOutput is no object");
            else if (property.NameEquals("systemMessage"))
                message = property.Value.GetString();
            else
                property.WriteTo(json);
        }

        json.WriteStartObject("hookSpecificOutput");
        WriteSpecific(json, specific, hookEvent, agent);
        json.WriteEndObject();
        json.WriteString("systemMessage", message == null ? user : message + "\n" + user);
    }

    private static void WriteSpecific(Utf8JsonWriter json, JsonElement? specific, string hookEvent, string agent)
    {
        var field = IsDeny(specific) ? "permissionDecisionReason" : "additionalContext";
        string? said = null;
        if (specific is { } given)
        {
            foreach (var property in given.EnumerateObject())
            {
                if (property.NameEquals(field))
                    said = property.Value.GetString();
                else
                    property.WriteTo(json);
            }
        }

        if (specific?.TryGetProperty("hookEventName", out _) != true)
            json.WriteString("hookEventName", hookEvent);
        json.WriteString(field, said == null ? agent : said + "\n\n" + agent);
    }

    private static bool IsDeny(JsonElement? specific) =>
        specific is { } given && given.TryGetProperty("permissionDecision", out var decision)
        && decision.ValueKind == JsonValueKind.String && decision.GetString() == "deny";

    private static string Object(string hookEvent, string? decisionField, string? decision, string field, string text, string user) => Write(json =>
    {
        json.WriteStartObject("hookSpecificOutput");
        json.WriteString("hookEventName", hookEvent);
        if (decisionField != null)
            json.WriteString(decisionField, decision);
        json.WriteString(field, text);
        json.WriteEndObject();
        json.WriteString("systemMessage", user);
    });

    // One object, ASCII-escaped as the guard's own, so a shell that re-encodes stdout cannot break it.
    private static string Write(Action<Utf8JsonWriter> body)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            body(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray()) + Environment.NewLine;
    }

    private static string WithLine(string text, string line) =>
        text.Length == 0 || text.EndsWith('\n') ? text + line + Environment.NewLine : text + Environment.NewLine + line + Environment.NewLine;
}
