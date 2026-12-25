namespace DynaDocs.Commands;

using System.Text.Json.Nodes;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    /// <summary>
    /// The host memory folders DR 055 closes to agent writes. Claude: projects/*/memory/ and
    /// agent-memory*/ under every ~/.claude* profile and CLAUDE_CONFIG_DIR, any .claude/agent-memory*/
    /// (the project's), and each autoMemoryDirectory the settings name. Codex: $CODEX_HOME/memories/.
    /// Reads stay open; the guard stops accidents, so only plain paths are matched.
    /// </summary>
    internal sealed record HostMemoryFolders(
        string Home, string? ClaudeConfigDir, string CodexHome, IReadOnlyList<string> AutoMemoryDirectories)
    {
        public static HostMemoryFolders Load(string? projectRoot)
        {
            var home = Normalize(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "");
            var configDir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
            configDir = string.IsNullOrWhiteSpace(configDir) ? null : Normalize(configDir, home);
            var codexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
            codexHome = string.IsNullOrWhiteSpace(codexHome) ? $"{home}/.codex" : Normalize(codexHome, home);

            var settingsFiles = new List<string> { Path.Combine(configDir ?? $"{home}/.claude", "settings.json") };
            if (projectRoot != null)
            {
                settingsFiles.Add(Path.Combine(projectRoot, ".claude", "settings.json"));
                settingsFiles.Add(Path.Combine(projectRoot, ".claude", "settings.local.json"));
            }

            var autoMemory = settingsFiles
                .Select(ReadAutoMemoryDirectory)
                .Where(dir => dir != null)
                .Select(dir => Normalize(dir!, home))
                .Where(dir => Path.IsPathRooted(dir))
                .ToList();
            return new HostMemoryFolders(home, configDir, codexHome, autoMemory);
        }

        public bool Contains(string path)
        {
            var normalized = Normalize(path, Home);
            if (AutoMemoryDirectories.Append($"{CodexHome}/memories").Any(dir => IsUnder(normalized, dir)))
                return true;

            var segments = normalized.Split('/');
            for (var i = 0; i + 1 < segments.Length; i++)
            {
                if (segments[i].Equals(".claude", StringComparison.OrdinalIgnoreCase) && IsAgentMemory(segments[i + 1]))
                    return true;
            }

            return ClaudeRootRemainders(normalized).Any(rest =>
                (rest.Length > 0 && IsAgentMemory(rest[0]))
                || (rest.Length >= 3 && rest[0].Equals("projects", StringComparison.OrdinalIgnoreCase)
                    && rest[2].Equals("memory", StringComparison.OrdinalIgnoreCase)));
        }

        // The segments below each Claude config root the path sits under: a ~/.claude* profile, or
        // CLAUDE_CONFIG_DIR.
        private IEnumerable<string[]> ClaudeRootRemainders(string normalized)
        {
            if (!string.IsNullOrEmpty(Home) && normalized.StartsWith(Home + "/", StringComparison.OrdinalIgnoreCase))
            {
                var underHome = normalized[(Home.Length + 1)..].Split('/');
                if (underHome[0].StartsWith(".claude", StringComparison.OrdinalIgnoreCase))
                    yield return underHome[1..];
            }

            if (ClaudeConfigDir != null && normalized.StartsWith(ClaudeConfigDir + "/", StringComparison.OrdinalIgnoreCase))
                yield return normalized[(ClaudeConfigDir.Length + 1)..].Split('/');
        }

        private static bool IsAgentMemory(string segment) =>
            segment.StartsWith("agent-memory", StringComparison.OrdinalIgnoreCase);

        private static bool IsUnder(string path, string folder) =>
            path.Equals(folder, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);

        // Forward slashes, '~' expanded, a Git Bash /c/ drive mount read as C:/, '..' collapsed.
        private static string Normalize(string path, string home)
        {
            var p = path.Trim().Replace('\\', '/');
            if (p == "~" || p.StartsWith("~/", StringComparison.Ordinal))
                p = home + p[1..];
            if (OperatingSystem.IsWindows() && p.Length >= 3 && p[0] == '/' && char.IsLetter(p[1]) && p[2] == '/')
                p = $"{char.ToUpperInvariant(p[1])}:{p[2..]}";
            return PathUtils.CollapseRelativeSegments(p).TrimEnd('/');
        }

        private static string? ReadAutoMemoryDirectory(string settingsPath)
        {
            try
            {
                if (!File.Exists(settingsPath))
                    return null;
                var value = JsonNode.Parse(File.ReadAllText(settingsPath))?["autoMemoryDirectory"];
                return value is JsonValue json && json.TryGetValue<string>(out var dir) && dir.Length > 0 ? dir : null;
            }
            catch (Exception)
            {
                // A settings file the guard cannot read names no memory folder; Claude reports it.
                return null;
            }
        }
    }

    /// <summary>
    /// Blocks a file-tool write (Write, Edit, NotebookEdit, apply_patch) whose target is a host
    /// memory folder (DR 055). Reads fall through.
    /// </summary>
    private static int? BlockIfHostMemoryWrite(GuardContext ctx, GuardEnv env)
    {
        var targets = IsMutatingCall(ctx.Action, ctx.ToolName) && !string.IsNullOrEmpty(ctx.FilePath)
            ? ctx.WriteTargets.Select(t => t.Path).Prepend(ctx.FilePath)
            : ctx.WriteTargets.Select(t => t.Path);
        var hit = targets.FirstOrDefault(env.Memory.Contains);
        return hit == null ? null : ReportHostMemoryWrite(hit, null);
    }

    private static int ReportHostMemoryWrite(string path, string? detected)
    {
        Console.Error.WriteLine("BLOCKED: Agents do not write host memory (DR 055).");
        Console.Error.WriteLine($"  Path: {path}");
        if (detected != null)
            Console.Error.WriteLine($"  Detected: {detected}");
        Console.Error.WriteLine("  Put the lesson in a skill, a Decision Record or a doc instead.");
        // Projects carry no DR 055 of their own: cite the record at this CLI's release tag.
        Console.Error.WriteLine($"  See https://github.com/bodnarbalazs/dydo/blob/v{DydoVersion.Current}" +
            "/dydo/project/decisions/055-native-agent-memory-off-and-guarded.md");
        return ExitCodes.ToolError;
    }

    /// <summary>
    /// Sub-agent tool calls (agent_id present). Bash runs the shared pipeline with the worker's
    /// dydo-subcommand limit; direct file ops get the host-memory write block, then off-limits and
    /// protected checks, host memory reads exempt from off-limits.
    /// </summary>
    private static int HandleWorkerCall(
        GuardContext ctx, string? filePath, string? searchPath,
        OffLimitsService offLimitsService, IBashCommandAnalyzer bashAnalyzer,
        GuardEnv env)
    {
        if (ShouldRouteToShellHandler(ctx.ToolName, ctx.BashCommand))
            return HandleBashCommand(ctx, offLimitsService, bashAnalyzer, env, isWorker: true);

        var memoryWrite = BlockIfHostMemoryWrite(ctx, env);
        if (memoryWrite != null) return memoryWrite.Value;

        var directory = ExecutionDirectory(ctx);
        var checkPath = filePath ?? searchPath;
        if (!string.IsNullOrEmpty(checkPath) && !env.Memory.Contains(checkPath))
        {
            var offLimitsBlock = BlockIfPathOffLimits(checkPath, offLimitsService, directory);
            if (offLimitsBlock != null) return offLimitsBlock.Value;
        }

        if (!string.IsNullOrEmpty(filePath))
        {
            if (IsMutatingCall(ctx.Action, ctx.ToolName))
            {
                var protectedBlock = BlockIfPathProtected(filePath, directory, offLimitsService);
                if (protectedBlock != null) return protectedBlock.Value;
            }
        }

        var patchBlock = BlockIfPatchTargetOffLimitsOrProtected(ctx, offLimitsService);
        if (patchBlock != null) return patchBlock.Value;

        return CheckNewFileNudges(NewFileCandidates(ctx), ctx.Cwd, env) ?? ExitCodes.Success;
    }

    /// <summary>
    /// A Codex apply_patch carries no file_path, so the off-limits and protected tiers judge each
    /// of its targets, Update File and Delete File included; every one writes or deletes. Targets
    /// arrive resolved by <see cref="ResolvePatchTargets"/>.
    /// </summary>
    private static int? BlockIfPatchTargetOffLimitsOrProtected(GuardContext ctx, OffLimitsService offLimitsService)
    {
        var directory = ExecutionDirectory(ctx);
        foreach (var target in ctx.WriteTargets.Where(t => t.FromPatch))
        {
            var block = BlockIfPathOffLimits(target.Path, offLimitsService, directory)
                ?? BlockIfPathProtected(target.Path, directory, offLimitsService);
            if (block != null) return block;
        }

        return null;
    }

    /// <summary>
    /// One resolver for every tier that judges a patch target (host memory, off-limits, protected),
    /// so they cannot drift: a relative target resolves where Codex applies it, the hook cwd or,
    /// without one, the process working directory, '..' collapsed. A '~' path stays as written for
    /// host memory to expand. A Claude tool path is left to its own normalisation.
    /// </summary>
    internal static IReadOnlyList<WriteTarget> ResolvePatchTargets(IReadOnlyList<WriteTarget> targets, string? cwd)
    {
        var baseDir = string.IsNullOrEmpty(cwd) ? Environment.CurrentDirectory : cwd;
        return targets
            .Select(t => t.FromPatch && !t.Path.StartsWith('~')
                ? t with { Path = PathUtils.CollapseRelativeSegments(Path.Combine(baseDir, t.Path)) }
                : t)
            .ToList();
    }

    // New-file nudges stay new-file by tier: only targets that can create a file, whatever is on disk.
    private static List<string> NewFileCandidates(GuardContext ctx) =>
        ctx.WriteTargets.Where(t => t.MayCreate).Select(t => t.Path).ToList();

    /// <summary>
    /// One copy for every lane so the block message cannot drift. A lift record's folder is
    /// off-limits too (DR 075 §9), read from <paramref name="directory"/>, where the call runs.
    /// </summary>
    internal static int? BlockIfPathOffLimits(string path, IOffLimitsService offLimitsService, string directory)
    {
        var offLimitsPattern = offLimitsService.IsPathOffLimits(path) ?? LiftRecordPattern(path, directory);
        if (offLimitsPattern == null)
            return null;

        Console.Error.WriteLine("BLOCKED: Path is off-limits to all agents.");
        Console.Error.WriteLine($"  Path: {path}");
        Console.Error.WriteLine($"  Pattern: {offLimitsPattern}");
        Console.Error.WriteLine("  Configure exceptions in dydo/files-off-limits.md");
        return ExitCodes.ToolError;
    }

    /// <summary>
    /// Shared protected-tier check (DR 045 §10) for a path the caller is about to change.
    /// Callers gate on the operation being a write or a delete; this one only decides whether
    /// the path is protected and not lifted (DR 075 §9), and reports it. Every write route meets the
    /// lift here: the tier matches the path as written, and the lift reads it from
    /// <paramref name="directory"/>, where the call runs. <paramref name="detected"/> carries the bash
    /// analyzer's op description so a shell block names what it saw.
    /// </summary>
    internal static int? BlockIfPathProtected(
        string path, string directory, OffLimitsService offLimitsService, string? detected = null)
    {
        var protectedPattern = offLimitsService.IsPathProtected(path);
        if (protectedPattern == null || IsLifted(path, directory, offLimitsService))
            return null;

        Console.Error.WriteLine("BLOCKED: Path is protected - every agent may read it, none may write or delete it.");
        Console.Error.WriteLine($"  Path: {path}");
        Console.Error.WriteLine($"  Pattern: {protectedPattern}");
        if (detected != null)
            Console.Error.WriteLine($"  Detected: {detected}");
        Console.Error.WriteLine("  This file is human-owned: read it freely, and ask the user for any change.");
        return ExitCodes.ToolError;
    }

    private static int HandleSearchTool(
        string? searchPath, string? toolName, string directory, IOffLimitsService offLimitsService)
    {
        if (string.Equals(toolName, "agent", StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("NOTICE: You invoked Claude Code's built-in Agent tool. Sub-agent tool calls run in "
                + "the Tier-2 worker lane: anonymous, governed by the universal guard layers "
                + "(off-limits, dangerous-bash, nudges).");
        }

        if (!string.IsNullOrEmpty(searchPath))
        {
            var offLimitsBlock = BlockIfPathOffLimits(searchPath, offLimitsService, directory);
            if (offLimitsBlock != null) return offLimitsBlock.Value;
        }

        return ExitCodes.Success;
    }
}
