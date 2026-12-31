namespace DynaDocs.Commands;

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Serialization;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class InitCommand
{
    private const string ClaudeSettings = ".claude/settings.json";

    private static void CheckClaudeFiles(string projectRoot)
    {
        var shared = PathContainment.Real(ClaudeSettings, projectRoot);
        var local = PathContainment.Real(ClaudeSettingsEntry, projectRoot);
        const string advice = $"{ClaudeSettings} and {ClaudeSettingsEntry} must be separate files so the allow list stays local. Separate them, then repeat the same command.";
        if (PathContainment.Same(shared, local))
            throw new InvalidDataException(advice);

        if (!File.Exists(shared) || !File.Exists(local) || new FileInfo(shared).Length != new FileInfo(local).Length)
            return;
        try
        {
            using var exclusive = File.OpenHandle(local, FileMode.Open, FileAccess.Read, FileShare.None);
            using var other = File.OpenHandle(shared);
        }
        catch (IOException ex)
        {
            throw new InvalidDataException($"Close any open settings files. {advice}", ex);
        }
    }

    private static string? EditClaudeSettings(JsonObject root)
    {
        const string relativePath = ClaudeSettings;
        const string key = "env.CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH";

        JsonObject env;
        if (!root.TryGetPropertyValue("env", out var envNode))
        {
            env = new JsonObject();
            root["env"] = env;
        }
        else if (envNode is JsonObject existingEnv)
        {
            env = existingEnv;
        }
        else
        {
            throw HostSettingError(relativePath, "object at env", DescribeJson(envNode));
        }

        if (!env.TryGetPropertyValue("CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH", out var depthNode))
        {
            env["CLAUDE_CODE_MAX_SUBAGENT_SPAWN_DEPTH"] = "3";
        }
        else if (depthNode is not JsonValue value ||
                 !value.TryGetValue<string>(out var depth) || !IsCanonicalDepth(depth, 3))
        {
            throw HostSettingError(relativePath, $"{key} JSON string canonical unsigned integer >= 3",
                DescribeJson(depthNode));
        }

        string? notice = null;
        var hasMemory = root.TryGetPropertyValue("autoMemoryEnabled", out var memoryNode);
        if (!hasMemory || memoryNode is not JsonValue memory || !memory.TryGetValue<bool>(out var on) || on)
        {
            if (hasMemory)
                notice = MemoryOffNotice(relativePath, $"autoMemoryEnabled = {memoryNode?.ToJsonString() ?? "null"}");
            root["autoMemoryEnabled"] = false;
        }

        ConfigureGuardHook(root, GuardMatcher, ClaudeGuardHookCommand);
        ConfigureGuardHook(root, PostWriteMatcher, ClaudePostWriteHookCommand, "PostToolUse");
        RemoveDydoHooks(root, "Stop", DydoStopHookCommand);
        return notice;
    }

    private static bool IsCanonicalDepth(string value, int minimum) =>
        Regex.IsMatch(value, @"^(0|[1-9][0-9]*)$") &&
        BigInteger.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed >= minimum;

    private static string DescribeJson(JsonNode? value) => value switch
    {
        null => "null",
        JsonValue jsonValue when jsonValue.TryGetValue<string>(out var text) => $"string \"{text}\"",
        JsonObject => "object",
        JsonArray => "array",
        _ => value.ToJsonString()
    };

    // QUIRK(Claude Code): its auto mode drops a blanket shell rule and keeps a narrow one.
    private static readonly string[] DydoAllowEntries =
    {
        "Bash(dydo:*)",
        "PowerShell(dydo:*)",
        "Bash(dydo clean:*)",
        "PowerShell(dydo clean:*)",
        "Bash(dydo archive clean:*)",
        "PowerShell(dydo archive clean:*)",
        "Bash(dydo merge:*)",
        "PowerShell(dydo merge:*)"
    };

    private static string? EditClaudeLocalSettings(JsonObject settings)
    {
        RemoveDydoHooks(settings, "PreToolUse", GuardHookCommand, ClaudeGuardHookCommand);
        RemoveDydoHooks(settings, "Stop", DydoStopHookCommand);
        ConfigureAllowList(settings);
        return null;
    }

    private const string GuardMatcher =
        "Edit|Write|Read|Bash|Glob|Grep|Agent|EnterPlanMode|ExitPlanMode|PowerShell|NotebookEdit";

    private static void ConfigureAllowList(JsonNode settings)
    {
        var permissions = settings["permissions"]?.AsObject() ?? new JsonObject();
        settings["permissions"] = permissions;

        var allow = permissions["allow"]?.AsArray() ?? new JsonArray();
        permissions["allow"] = allow;

        foreach (var entry in DydoAllowEntries)
        {
            var hasEntry = allow.Any(existing => existing?.GetValue<string>() == entry);
            if (!hasEntry)
                allow.Add((JsonNode)entry);
        }
    }

    private static void ReconcileClaudeEntryFiles(string projectRoot)
    {
        var claudeMd = Path.Combine(projectRoot, "CLAUDE.md");
        if (CanOpen(claudeMd))
            ReconcileClaudeMd(claudeMd, projectRoot);

        var claudeLocalMd = Path.Combine(projectRoot, "CLAUDE.local.md");
        if (CanOpen(claudeLocalMd) && !ImportsFirst(claudeLocalMd, "@AGENTS.md"))
            ConsoleOutput.WriteWarning("  ! CLAUDE.local.md stops Claude Code reading AGENTS.md. Put @AGENTS.md at its top, or set Project instructions to claude-md-and-agents-md.");
        var dotClaudeMd = Path.Combine(projectRoot, ".claude", "CLAUDE.md");
        if (CanOpen(dotClaudeMd) && !ImportsFirst(dotClaudeMd, "@../AGENTS.md"))
            ConsoleOutput.WriteWarning("  ! .claude/CLAUDE.md stops Claude Code reading AGENTS.md. Put @../AGENTS.md at its top.");
    }

    private static void ReconcileClaudeMd(string claudeMd, string projectRoot)
    {
        var agentsMd = Path.Combine(projectRoot, "AGENTS.md");
        var content = EntryText(claudeMd);
        var sameText = content != null && content == EntryText(agentsMd);
        var agentsIsLink = new FileInfo(agentsMd).LinkTarget != null;

        if (sameText && agentsIsLink)
        {
            Console.WriteLine("  ✓ Kept CLAUDE.md: AGENTS.md is a link and reads the same text");
        }
        else if (!agentsIsLink && (sameText || IsGenerated(content, projectRoot)))
        {
            File.Delete(claudeMd);
            Console.WriteLine("  ✓ Removed CLAUDE.md, a copy of the entry point: Claude Code reads AGENTS.md");
        }
        else if (!ImportsFirst(claudeMd, "@AGENTS.md"))
        {
            ConsoleOutput.WriteWarning("  ! CLAUDE.md hides AGENTS.md from Claude Code. Move its content into AGENTS.md, or put @AGENTS.md at its top.");
        }
    }

    private static bool IsGenerated(string? content, string projectRoot) =>
        content != null &&
        (content == NormalizeEntry(ScaffoldTree.EntryPoint(Path.GetFileName(projectRoot))) || ReleasedEntryPoints.Generated(content));

    private static string? EntryText(string path) =>
        CanOpen(path) && StoredText.Read(path) is { Exact: true } stored ? NormalizeEntry(stored.Text.TrimStart('\uFEFF')) : null;

    private static bool CanOpen(string path)
    {
        if (!File.Exists(path))
            return false;
        try
        {
            using var file = File.OpenRead(path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static bool ImportsFirst(string path, string import) =>
        File.ReadLines(path).FirstOrDefault(line => !string.IsNullOrWhiteSpace(line))?.Trim() == import;

    private static string NormalizeEntry(string content) =>
        content.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
}
