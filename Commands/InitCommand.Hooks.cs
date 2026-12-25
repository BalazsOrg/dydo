namespace DynaDocs.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;
using DynaDocs.Serialization;
using DynaDocs.Services;

/// <summary>
/// The guard hook entries both hosts' JSON settings carry.
/// </summary>
public static partial class InitCommand
{
    // The PostToolUse entry runs the same guard after a file write lands, for the skill-comment
    // nudge (DYD-1885, DYD-1909): Claude's file-writing tools, and Codex's apply_patch under its three names.
    private const string PostWriteMatcher = "Write|Edit|MultiEdit";
    private const string CodexPostWriteMatcher = "apply_patch|Edit|Write";

    // The Claude Code hook alone carries the host marker: it is the guard's only proof that the
    // host can answer an ask (the mode-set rerun). The Codex hook stays unmarked, so it is denied.
    private const string GuardHookCommand = "dydo guard";
    private const string ClaudeGuardHookCommand = ClaudeGuardWiring.HookCommand;

    // The PostToolUse hook's own marker picks the guard's never-blocking lane before it reads the payload.
    private const string PostWriteHookCommand = GuardHookCommand + " --post-write";
    private const string ClaudePostWriteHookCommand = ClaudeGuardHookCommand + " --post-write";

    // Every guard command dydo wires, in any event: one entry per event is dydo's, whichever it was.
    private static readonly string[] DydoGuardCommands =
        [GuardHookCommand, ClaudeGuardHookCommand, PostWriteHookCommand, ClaudePostWriteHookCommand];

    // dydo installs no Stop hook, and `dydo guard --stop` is not a guard option, so a Stop entry
    // running it would fail every turn end.
    private const string DydoStopHookCommand = "dydo guard --stop";

    // Exactly one dydo guard entry under the event, standing where dydo's first one stood, so a
    // rerun changes nothing and foreign entries keep their place.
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
        // Every entry before the first holds no dydo command and survives, so first stays in range.
        RemoveDydoGuardEntries(entries, DydoGuardCommands);

        var hookCommand = new JsonObject
        {
            ["type"] = "command",
            ["command"] = guardCommand
        };
        var hooksArray = new JsonArray();
        hooksArray.Add((JsonNode)hookCommand);

        var guardEntry = new JsonObject
        {
            ["matcher"] = matcher,
            ["hooks"] = hooksArray
        };
        entries.Insert(first < 0 ? entries.Count : first, guardEntry);
    }

    // An event array dydo empties goes with it, and so does a hooks object it empties; one that
    // was already empty is the user's and stays.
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

    // A missing, malformed or non-object file starts fresh.
    private static JsonObject LoadJsonSettings(string? original)
    {
        if (original == null)
            return new JsonObject();
        try
        {
            return JsonText.Parse(original) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    // Removes only exact dydo-managed hook commands, leaving custom hooks in mixed entries intact.
    // An entry goes only when that empties it; one already empty is the user's.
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
