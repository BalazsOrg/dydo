namespace DynaDocs.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;
using DynaDocs.Serialization;
using DynaDocs.Services;

/// <summary>
/// How init and --join edit a host's JSON settings, and the guard hook entries both hosts' files carry.
/// </summary>
public static partial class InitCommand
{
    private static HostSetting PrepareJsonSettings(string projectRoot, string relativePath, Func<JsonObject, string?> edit)
    {
        var path = Path.Combine(projectRoot, relativePath);
        var source = StoredText.ReadBytes(path);
        var original = StoredText.FromBytes(source);
        var root = ParseSettings(original, relativePath);
        try
        {
            var notice = edit(root);
            var content = JsonText.Render(original?.Text, root);
            return new HostSetting(path, source, content == original?.Text ? null : JsonText.Encode(original, content), notice);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            throw HostSettingError(relativePath, "each key once, with the type the host gives it", ex.Message);
        }
    }

    private static JsonObject ParseSettings(StoredText? original, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(original?.Text.TrimStart('\uFEFF')))
            return new JsonObject();
        if (!original.Exact)
            throw HostSettingError(relativePath, $"{original.Encoding.WebName} text", "bytes that are not");
        try
        {
            return JsonText.Parse(original.Text) as JsonObject
                ?? throw HostSettingError(relativePath, "JSON object root", "non-object root");
        }
        catch (JsonException ex)
        {
            throw HostSettingError(relativePath, "valid JSON object root, without comments or trailing commas",
                $"malformed JSON ({ex.Message})");
        }
    }

    private const string PostWriteMatcher = "Write|Edit|MultiEdit";
    private const string CodexPostWriteMatcher = "apply_patch|Edit|Write";

    private const string GuardHookCommand = "dydo guard";
    private const string ClaudeGuardHookCommand = ClaudeGuardWiring.HookCommand;

    private const string PostWriteHookCommand = GuardHookCommand + " --post-write";
    private const string ClaudePostWriteHookCommand = ClaudeGuardHookCommand + " --post-write";

    private static readonly string[] DydoGuardCommands =
        [GuardHookCommand, ClaudeGuardHookCommand, PostWriteHookCommand, ClaudePostWriteHookCommand];

    private const string DydoStopHookCommand = "dydo guard --stop";

    private static void ConfigureGuardHook(JsonNode settings, string matcher, string guardCommand = GuardHookCommand,
        string eventName = "PreToolUse")
    {
        var hooks = settings["hooks"]?.AsObject() ?? new JsonObject();
        settings["hooks"] = hooks;

        var entries = hooks[eventName]?.AsArray() ?? new JsonArray();
        hooks[eventName] = entries;

        var first = entries.ToList().FindIndex(entry => entry is JsonObject candidate &&
            candidate["hooks"] is JsonArray entryHooks &&
            entryHooks.Any(hook => IsCommand(hook, DydoGuardCommands)));
        var guardEntry = first < 0 ? new JsonObject() : entries[first]!.AsObject();
        var hookCommand = (guardEntry["hooks"] as JsonArray)?
            .First(hook => IsCommand(hook, DydoGuardCommands))?.AsObject() ?? new JsonObject();
        RemoveDydoGuardEntries(entries, DydoGuardCommands);

        if (guardEntry.Parent != null)
            guardEntry = guardEntry.DeepClone().AsObject();
        hookCommand["type"] = "command";
        hookCommand["command"] = guardCommand;
        guardEntry["matcher"] = matcher;
        guardEntry["hooks"] = new JsonArray(hookCommand);
        entries.Insert(first < 0 ? entries.Count : first, guardEntry);
    }

    private static void RemoveDydoHooks(JsonObject settings, string eventName, params string[] commands)
    {
        if (settings["hooks"] is not JsonObject hooks || hooks[eventName] is not JsonArray entries || entries.Count == 0)
            return;

        RemoveDydoGuardEntries(entries, commands);
        if (entries.Count > 0)
            return;
        hooks.Remove(eventName);
        if (hooks.Count == 0)
            settings.Remove("hooks");
    }

    private static void RemoveDydoGuardEntries(JsonArray entries, params string[] managedCommands)
    {
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i] is not JsonObject entry ||
                entry["hooks"] is not JsonArray entryHooks ||
                entryHooks.Count == 0)
                continue;

            for (int hookIndex = entryHooks.Count - 1; hookIndex >= 0; hookIndex--)
            {
                if (IsCommand(entryHooks[hookIndex], managedCommands))
                    entryHooks.RemoveAt(hookIndex);
            }

            if (entryHooks.Count == 0)
                entries.RemoveAt(i);
        }
    }

    private static bool IsCommand(JsonNode? hook, params string[] commands) =>
        hook is JsonObject entry &&
        entry["command"] is JsonValue commandNode &&
        commandNode.TryGetValue<string>(out var command) &&
        commands.Contains(command);
}
