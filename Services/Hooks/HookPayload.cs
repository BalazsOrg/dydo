namespace DynaDocs.Services.Hooks;

using System.Text;
using System.Text.Json;

/// <summary>
/// The normalized input every hook reads (DR 075 §7): one shape for both hosts, version 1.
/// <code>
/// {"version": 1, "event": "PreToolUse", "host": "claude", "session": "...", "tool": "bash",
///  "action": "execute", "paths": ["/abs/file"], "command": "ls", "cwd": "/abs/dir", "projectRoot": "/abs/dir",
///  "toolInput": {"command": "ls", "description": "List files"}}
/// </code>
/// <list type="bullet">
/// <item><c>event</c>: <c>PreToolUse</c> or <c>PostToolUse</c>.</item>
/// <item><c>host</c>: <c>claude</c>, <c>codex</c>, or null when the call does not say.</item>
/// <item><c>tool</c>: the host's tool name in lower case.</item>
/// <item><c>action</c>: <c>read</c>, <c>write</c>, <c>edit</c> or <c>execute</c>; null for any other tool.</item>
/// <item><c>paths</c>: the paths the call names, absolute.</item>
/// <item><c>command</c>: a shell tool's command line, else null.</item>
/// <item><c>cwd</c>: where the call runs, and where a process hook runs. <c>projectRoot</c>: the nearest
/// dydo.json's directory, null outside a project.</item>
/// <item><c>toolInput</c>: the host's own tool input, as it sent it, such as an edit's text; its shape is
/// the host's. Null when the call carries none.</item>
/// </list>
/// A new field leaves the version as it is; a field that changes its meaning or goes raises it.
/// </summary>
public sealed class HookPayload(
    HookEvent hookEvent, HookHost? host, string session, string? tool, string? action,
    IReadOnlyList<string> paths, string? command, string cwd, string? projectRoot, string? toolInput = null)
{
    public const int Version = 1;

    // The note a host's own tool schema has the model write beside a shell call, free text it may reword
    // on any attempt: Claude Code's Bash and PowerShell description of what the command does, and the
    // justification Codex's shell tools carry to ask for approval. On any other tool, a field of the same
    // name is input like the rest.
    private static readonly Dictionary<(HookHost Host, string Tool), string> Notes = new()
    {
        [(HookHost.Claude, "bash")] = "description",
        [(HookHost.Claude, "powershell")] = "description",
        [(HookHost.Codex, "bash")] = "justification",
        [(HookHost.Codex, "shell_command")] = "justification",
        [(HookHost.Codex, "exec")] = "justification",
        [(HookHost.Codex, "local_shell")] = "justification",
        [(HookHost.Codex, "unified_exec")] = "justification",
    };

    private string? _json;
    private string? _identity;

    public HookEvent Event => hookEvent;

    public HookHost? Host => host;

    public string Session => session;

    public string? Tool => tool;

    public string? Action => action;

    public IReadOnlyList<string> Paths => paths;

    public string? Command => command;

    public string Cwd => cwd;

    public string? ProjectRoot => projectRoot;

    /// <summary>The host's tool input as JSON text, as it sent it.</summary>
    public string? ToolInput => toolInput;

    /// <summary>The payload as a process hook reads it on stdin.</summary>
    public string Json => _json ??= Write(canonical: false);

    /// <summary>
    /// The call as the warn register tells attempts apart: this payload with its tool input canonical,
    /// keys in order, and without the note the host's shell tool schema defines (Claude Code's Bash and
    /// PowerShell <c>description</c>, Codex's shell <c>justification</c>). An edit, a patch or a query that
    /// changes is another attempt; a shell retry that only rewords its note is the same one.
    /// </summary>
    public string Identity => _identity ??= Write(canonical: true);

    private string Write(bool canonical)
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
            json.WritePropertyName("toolInput");
            WriteToolInput(json, canonical);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private void WriteToolInput(Utf8JsonWriter json, bool canonical)
    {
        if (toolInput == null)
        {
            json.WriteNullValue();
            return;
        }

        using var document = JsonDocument.Parse(toolInput);
        if (canonical)
            WriteCanonical(json, document.RootElement, NoteOf(host, tool));
        else
            document.RootElement.WriteTo(json);
    }

    private static string? NoteOf(HookHost? host, string? tool) =>
        host is { } known && tool != null && Notes.TryGetValue((known, tool), out var note) ? note : null;

    // The tool input's own top-level note is left out; nothing below the top level is.
    private static void WriteCanonical(Utf8JsonWriter json, JsonElement element, string? note)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                json.WriteStartObject();
                foreach (var property in element.EnumerateObject()
                    .Where(property => property.Name != note)
                    .OrderBy(property => property.Name, StringComparer.Ordinal))
                {
                    json.WritePropertyName(property.Name);
                    WriteCanonical(json, property.Value, note: null);
                }
                json.WriteEndObject();
                break;
            case JsonValueKind.Array:
                json.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteCanonical(json, item, note: null);
                json.WriteEndArray();
                break;
            default:
                element.WriteTo(json);
                break;
        }
    }
}
