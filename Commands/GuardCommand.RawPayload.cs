namespace DynaDocs.Commands;

using System.Text.Json;

/// <summary>
/// Fields read from a hook payload's raw JSON, beside its typed reading: the event of a payload the typed
/// reading failed on, and the tool input as the host sent it, which the hooks receive.
/// </summary>
public static partial class GuardCommand
{
    // The top-level hook_event_name string of a payload whose typed reading failed; null when there is none.
    private static string? EventNameOf(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("hook_event_name", out var name)
                && name.ValueKind == JsonValueKind.String
                ? name.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The payload's tool_input object as JSON text; null when there is none.
    private static string? ToolInputOf(string? payload)
    {
        if (payload == null)
            return null;
        try
        {
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("tool_input", out var input)
                && input.ValueKind == JsonValueKind.Object
                ? input.GetRawText()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
