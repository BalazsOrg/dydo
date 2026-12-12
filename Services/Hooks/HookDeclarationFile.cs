namespace DynaDocs.Services.Hooks;

using System.Text.Json;
using System.Text.RegularExpressions;
using DynaDocs.Services.Hooks.Plugins;

/// <summary>
/// A project hook's declaration, one file per hook, <c>hooks/&lt;folder&gt;/&lt;name&gt;.hook.json</c>:
/// <code>
/// {"run": ["sh", "check.sh"], "events": ["PreToolUse", "PostToolUse"],
///  "host": "claude", "matcher": "Bash|Write", "timeout": 5}
/// {"plugin": "MyHooks.NoSecrets", "events": ["PreToolUse"]}
/// </code>
/// <list type="bullet">
/// <item><c>run</c>: a process hook's program and its arguments, any of which may be empty. A word naming a file in the
/// hook's folder runs as that file.</item>
/// <item><c>plugin</c>, in place of <c>run</c>: a C# hook's class, by its full name, in the class library whose one
/// project file is in the hook's folder (<see cref="PluginHook"/>).</item>
/// <item><c>events</c>: <c>PreToolUse</c>, <c>PostToolUse</c> or both.</item>
/// <item><c>host</c>, optional: <c>claude</c> or <c>codex</c>; the hook is skipped on any other call.</item>
/// <item><c>matcher</c>, optional: a regular expression the whole tool name matches, in any case; every tool when absent.</item>
/// <item><c>timeout</c>, optional: the budget in seconds, 2 by default, at most what a wait can hold.</item>
/// </list>
/// A file the guard cannot read as this is a broken hook, with a notice on every call until it is fixed.
/// </summary>
public static class HookDeclarationFile
{
    public const string Suffix = ".hook.json";

    // Each kind of declaration is told its own keys, so a process hook's diagnostics read as they did before plugins.
    private static readonly string[] ProcessKeys = ["run", "events", "host", "matcher", "timeout"];
    private static readonly string[] PluginKeys = ["plugin", "events", "host", "matcher", "timeout"];

    /// <summary>The hook <paramref name="path"/> declares, named <c>&lt;folder&gt;/&lt;name&gt;</c>.</summary>
    public static IHook Read(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        var name = Path.GetFileName(folder) + "/" + Path.GetFileName(path)[..^Suffix.Length];
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = Checked(document.RootElement);
            return root.TryGetProperty("plugin", out var plugin)
                ? new PluginHook(name, folder, Entry(root, plugin), DeclarationOf(root))
                : new ProcessHook(name, folder, Run(root), DeclarationOf(root));
        }
        // A string the reader cannot decode, such as a lone surrogate escape, throws InvalidOperationException.
        catch (Exception ex) when (ex is HookFailedException or JsonException or InvalidOperationException
            or IOException or UnauthorizedAccessException)
        {
            return new UnreadableHook(name, $"{path} is not a hook declaration: {ex.Message}");
        }
    }

    private static JsonElement Checked(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new HookFailedException("it is not a JSON object");
        var names = root.EnumerateObject().Select(property => property.Name).ToList();
        if (names.FirstOrDefault(key => !ProcessKeys.Contains(key) && !PluginKeys.Contains(key)) is { } unknown)
        {
            var keys = names.Contains("plugin") ? PluginKeys : ProcessKeys;
            throw new HookFailedException($"'{unknown}' is no declaration key; the keys are {string.Join(", ", keys)}");
        }

        return root;
    }

    private static List<string> Run(JsonElement root)
    {
        var run = Words(root, "run");
        return run.Count > 0 && run[0].Length > 0
            ? run
            : throw new HookFailedException("'run' names no program");
    }

    private static string Entry(JsonElement root, JsonElement plugin)
    {
        if (root.TryGetProperty("run", out _))
            throw new HookFailedException("'run' and 'plugin' each say what runs the hook; a declaration names one");
        return plugin.ValueKind == JsonValueKind.String && plugin.GetString() is { } entry && !string.IsNullOrWhiteSpace(entry)
            ? entry
            : throw new HookFailedException("'plugin' must name the hook's class in its folder's C# library, such as \"MyHooks.NoSecrets\"");
    }

    private static HookDeclaration DeclarationOf(JsonElement root)
    {
        var events = Words(root, "events").Select(EventOf).ToHashSet();
        if (events.Count == 0)
            throw new HookFailedException("'events' names no event; name PreToolUse, PostToolUse or both");
        return new HookDeclaration(events, HostOf(root), MatcherOf(root), BudgetOf(root));
    }

    private static List<string> Words(JsonElement root, string key) =>
        root.TryGetProperty(key, out var value)
        && value.ValueKind == JsonValueKind.Array
        && value.EnumerateArray().All(word => word.ValueKind == JsonValueKind.String)
            ? [.. value.EnumerateArray().Select(word => word.GetString()!)]
            : throw new HookFailedException($"'{key}' must be an array of strings");

    private static HookEvent EventOf(string name) => name switch
    {
        nameof(HookEvent.PreToolUse) => HookEvent.PreToolUse,
        nameof(HookEvent.PostToolUse) => HookEvent.PostToolUse,
        _ => throw new HookFailedException($"'{name}' is no event; the events are PreToolUse and PostToolUse"),
    };

    private static HookHost? HostOf(JsonElement root) => Optional(root, "host", JsonValueKind.String)?.GetString() switch
    {
        null => null,
        "claude" => HookHost.Claude,
        "codex" => HookHost.Codex,
        var host => throw new HookFailedException($"'{host}' is no host; the hosts are claude and codex"),
    };

    private static Regex? MatcherOf(JsonElement root)
    {
        if (Optional(root, "matcher", JsonValueKind.String)?.GetString() is not { } pattern)
            return null;
        try
        {
            return HookDeclaration.ToolMatcher(pattern);
        }
        catch (ArgumentException ex)
        {
            throw new HookFailedException($"'matcher' is no regular expression: {ex.Message}");
        }
    }

    private static TimeSpan BudgetOf(JsonElement root)
    {
        if (Optional(root, "timeout", JsonValueKind.Number) is not { } timeout)
            return HookDeclaration.DefaultBudget;
        var budget = timeout.TryGetDouble(out var seconds) && seconds > 0 && seconds <= HookDeclaration.MaxBudget.TotalSeconds
            ? TimeSpan.FromSeconds(seconds)
            : TimeSpan.Zero;
        return budget > TimeSpan.Zero
            ? budget
            : throw new HookFailedException(
                $"'timeout' must be a positive number of seconds, at most {(long)HookDeclaration.MaxBudget.TotalSeconds}");
    }

    private static JsonElement? Optional(JsonElement root, string key, JsonValueKind kind)
    {
        if (!root.TryGetProperty(key, out var value))
            return null;
        return value.ValueKind == kind
            ? value
            : throw new HookFailedException($"'{key}' must be a {kind.ToString().ToLowerInvariant()}");
    }
}
