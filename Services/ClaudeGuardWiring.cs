namespace DynaDocs.Services;

using System.Text.Json;
using System.Text.Json.Nodes;
using DynaDocs.Models;
using DynaDocs.Serialization;

public static class ClaudeGuardWiring
{
    /// <summary>The <c>--host</c> value in the Claude Code hook command dydo init writes.</summary>
    public const string Host = "claude";

    public const string HookCommand = "dydo guard --host " + Host;

    private const string SettingsPath = ".claude/settings.json";

    private static readonly JsonDocumentOptions NoDuplicateKeys = new() { AllowDuplicateProperties = false };

    /// <summary>
    /// A warning when the project's committed Claude settings run no PreToolUse hook with exactly
    /// <see cref="HookCommand"/>, whatever its matcher; null when they do.
    /// </summary>
    public static ValidationIssue? Check(string projectRoot)
    {
        StoredText? stored;
        try
        {
            stored = StoredText.Read(Path.Combine(projectRoot, ".claude", "settings.json"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Warning("the file cannot be read. Make it readable, then run 'dydo init claude --join'.");
        }

        if (stored == null)
            return Unguarded("the file is missing");

        try
        {
            return Inspect(JsonNode.Parse(stored.Text.TrimStart('\uFEFF'), documentOptions: NoDuplicateKeys));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return UnguardedUntilFixed("the file is not valid JSON");
        }
    }

    private static ValidationIssue? Inspect(JsonNode? root)
    {
        if (root is not JsonObject settings)
            return UnguardedUntilFixed("the file is not a JSON object");
        var hooks = settings["hooks"];
        if (hooks is not (null or JsonObject))
            return UnguardedUntilFixed("its 'hooks' is not a JSON object");
        var entries = hooks?["PreToolUse"];
        if (entries is not (null or JsonArray))
            return UnguardedUntilFixed("its 'hooks.PreToolUse' is not a JSON array");
        return entries is JsonArray array && RunsGuard(array)
            ? null
            : Unguarded($"it has no PreToolUse hook running '{HookCommand}'");
    }

    private static bool RunsGuard(JsonArray entries) =>
        entries.OfType<JsonObject>()
            .Select(entry => entry["hooks"])
            .OfType<JsonArray>()
            .SelectMany(entryHooks => entryHooks.OfType<JsonObject>())
            .Any(hook => hook["command"] is JsonValue command &&
                         command.TryGetValue<string>(out var text) && text == HookCommand);

    private static ValidationIssue Unguarded(string reason) =>
        Warning($"{reason}. Run 'dydo init claude --join'.");

    private static ValidationIssue UnguardedUntilFixed(string reason) =>
        Warning($"{reason}. Fix the JSON, then run 'dydo init claude --join'.");

    private static ValidationIssue Warning(string detail) => new()
    {
        Severity = "warning",
        File = SettingsPath,
        Message = $"Cannot confirm the dydo guard for a fresh clone because {detail} Local settings were not checked."
    };
}
