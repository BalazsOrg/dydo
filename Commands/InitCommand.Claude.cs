namespace DynaDocs.Commands;

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Serialization;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// What init and --join do for Claude Code: its two settings files, and the CLAUDE.md files that hide AGENTS.md.
/// </summary>
public static partial class InitCommand
{
    private const string ClaudeSettings = ".claude/settings.json";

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

        // DR 055: native memory is off; a user's true is overridden and reported, not refused.
        string? notice = null;
        var hasMemory = root.TryGetPropertyValue("autoMemoryEnabled", out var memoryNode);
        if (!hasMemory || memoryNode is not JsonValue memory || !memory.TryGetValue<bool>(out var on) || on)
        {
            if (hasMemory)
                notice = MemoryOffNotice(relativePath, $"autoMemoryEnabled = {memoryNode?.ToJsonString() ?? "null"}");
            root["autoMemoryEnabled"] = false;
        }

        // The guard is project wiring every clone needs, so it rides the committed file.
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

    // The dydo clean and dydo merge entries are narrow on purpose: Claude Code's auto mode drops blanket
    // shell rules but keeps narrow ones, so these commands (safe by design) run without a prompt there too.
    private static readonly string[] DydoAllowEntries =
    {
        "Bash(dydo:*)",
        "PowerShell(dydo:*)",
        "Bash(dydo clean:*)",
        "PowerShell(dydo clean:*)",
        "Bash(dydo merge:*)",
        "PowerShell(dydo merge:*)"
    };

    // The Claude guard rides the committed .claude/settings.json (EditClaudeSettings). This
    // machine's settings.local.json keeps its allow list and own hooks; a guard an older dydo wired here goes,
    // or every tool call would run the guard twice.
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

    // Claude Code reads AGENTS.md only when no CLAUDE.md, CLAUDE.local.md or .claude/CLAUDE.md
    // is present. A CLAUDE.md that is dydo's own copy goes; anything the user wrote stays and warns,
    // unless it already imports AGENTS.md first.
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

    // CLAUDE.md goes only while AGENTS.md is a file of its own. A linked AGENTS.md may lead back to
    // CLAUDE.md, the only real file (DYD-4341), and comparing paths would not show it: the link may
    // pass through a linked folder, or name the file in another letter case.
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

    // Null for a file that is not text in its encoding: two such files that differ can read alike.
    private static string? EntryText(string path) =>
        CanOpen(path) && StoredText.Read(path) is { Exact: true } stored ? NormalizeEntry(stored.Text.TrimStart('\uFEFF')) : null;

    // File.Exists is true for a link that leads nowhere, or in a circle.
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

    // File.ReadLines drops a BOM; the first non-blank line, trimmed, must be the import.
    private static bool ImportsFirst(string path, string import) =>
        File.ReadLines(path).FirstOrDefault(line => !string.IsNullOrWhiteSpace(line))?.Trim() == import;

    private static string NormalizeEntry(string content) =>
        content.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
}
