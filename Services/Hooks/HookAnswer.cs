namespace DynaDocs.Services.Hooks;

using System.Text.Json;

/// <summary>A hook that bit: its severity and the message the agent is shown.</summary>
public sealed record HookAnswer(HookSeverity Severity, string Message)
{
    private const int ExcerptLength = 200;

    /// <summary>
    /// A process hook's stdout as its answer: null when it wrote only whitespace, else one JSON object,
    /// <c>{"severity": "notice" | "warn" | "block", "message": "..."}</c>. Anything else throws
    /// <see cref="HookFailedException"/>: the hook is broken.
    /// </summary>
    public static HookAnswer? Parse(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
            return null;

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(output);
        }
        catch (JsonException)
        {
            throw Malformed(output);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || Text(root, "severity") is not { } severity
                || Text(root, "message") is not { Length: > 0 } message
                || string.IsNullOrWhiteSpace(message))
                throw Malformed(output);
            return new HookAnswer(SeverityOf(severity), message);
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static HookSeverity SeverityOf(string severity) => severity.ToLowerInvariant() switch
    {
        "notice" => HookSeverity.Notice,
        "warn" => HookSeverity.Warn,
        "block" => HookSeverity.Block,
        _ => throw new HookFailedException($"it answered the unknown severity '{severity}'; a severity is notice, warn or block"),
    };

    private static HookFailedException Malformed(string output)
    {
        var text = output.Trim();
        var excerpt = text.Length > ExcerptLength ? text[..ExcerptLength] + "..." : text;
        return new HookFailedException($"its output is not {{\"severity\", \"message\"}} JSON: {excerpt}");
    }
}
