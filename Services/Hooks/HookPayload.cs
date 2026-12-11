namespace DynaDocs.Services.Hooks;

using System.Text;
using System.Text.Json;

/// <summary>
/// The normalized input every hook reads (DR 075 §7): one shape for both hosts, version 1.
/// <code>
/// {"version": 1, "event": "PreToolUse", "host": "claude", "session": "...", "tool": "bash",
///  "action": "execute", "paths": ["/abs/file"], "command": "ls", "cwd": "/abs/dir", "projectRoot": "/abs/dir"}
/// </code>
/// <list type="bullet">
/// <item><c>event</c>: <c>PreToolUse</c> or <c>PostToolUse</c>.</item>
/// <item><c>host</c>: <c>claude</c>, <c>codex</c>, or null when the call does not say.</item>
/// <item><c>tool</c>: the host's tool name in lower case.</item>
/// <item><c>action</c>: <c>read</c>, <c>write</c>, <c>edit</c> or <c>execute</c>; null for any other tool.</item>
/// <item><c>paths</c>: the paths the call names, absolute.</item>
/// <item><c>command</c>: a shell tool's command line, else null.</item>
/// <item><c>cwd</c>: where the call runs. <c>projectRoot</c>: the nearest dydo.json's directory, null outside a project.</item>
/// </list>
/// A new field leaves the version as it is; a field that changes its meaning or goes raises it.
/// </summary>
public sealed class HookPayload(
    HookEvent hookEvent, HookHost? host, string session, string? tool, string? action,
    IReadOnlyList<string> paths, string? command, string cwd, string? projectRoot)
{
    public const int Version = 1;

    private string? _json;

    public HookEvent Event => hookEvent;

    public HookHost? Host => host;

    public string Session => session;

    public string? Tool => tool;

    public string? Action => action;

    public IReadOnlyList<string> Paths => paths;

    public string? Command => command;

    public string Cwd => cwd;

    public string? ProjectRoot => projectRoot;

    /// <summary>The payload as a process hook reads it on stdin, and as the warn register keys it.</summary>
    public string Json => _json ??= Write();

    private string Write()
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("version", Version);
            json.WriteString("event", hookEvent.ToString());
            json.WriteString("host", host?.ToString().ToLowerInvariant());
            json.WriteString("session", session);
            json.WriteString("tool", tool);
            json.WriteString("action", action);
            json.WriteStartArray("paths");
            foreach (var path in paths)
                json.WriteStringValue(path);
            json.WriteEndArray();
            json.WriteString("command", command);
            json.WriteString("cwd", cwd);
            json.WriteString("projectRoot", projectRoot);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
