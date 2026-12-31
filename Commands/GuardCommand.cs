namespace DynaDocs.Commands;

using System.CommandLine;
using System.Text.Json;
using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Serialization;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    internal sealed record GuardEnv(DydoConfig? Config, string MarkerDir, string? ProjectRoot = null)
    {
        private HostMemoryFolders? _memory;

        public HostMemoryFolders Memory => _memory ??= HostMemoryFolders.Load(ProjectRoot);

        public static GuardEnv Load(string? basePath = null)
        {
            var configService = new ConfigService();
            return new GuardEnv(
                configService.LoadConfig(basePath),
                Path.Combine(configService.GetDydoRoot(basePath), "_system", ".local"),
                configService.GetProjectRoot(basePath));
        }
    }

    public static Command Create()
    {
        var actionOption = new Option<string?>("--action")
        {
            Description = "Action being attempted (edit, write, delete, read)"
        };

        var pathOption = new Option<string?>("--path")
        {
            Description = "Path being accessed"
        };

        var commandOption = new Option<string?>("--command")
        {
            Description = "Bash command to analyze"
        };

        var hostOption = new Option<string?>("--host")
        {
            Description = "The host whose hook runs the guard; dydo init writes 'claude' into the Claude Code hook"
        };

        var postWriteOption = new Option<bool>("--post-write")
        {
            Description = "Marks the PostToolUse hook dydo init writes: report on a landed write, never block"
        };

        var command = new Command("guard", "Check if current agent can perform action (used by hooks)");
        command.Options.Add(actionOption);
        command.Options.Add(pathOption);
        command.Options.Add(commandOption);
        command.Options.Add(hostOption);
        command.Options.Add(postWriteOption);
        command.Subcommands.Add(GuardLiftCommand.Create());

        command.SetAction(parseResult =>
        {
            var cliAction = parseResult.GetValue(actionOption);
            var cliPath = parseResult.GetValue(pathOption);
            var cliCommand = parseResult.GetValue(commandOption);
            var host = parseResult.GetValue(hostOption);
            return parseResult.GetValue(postWriteOption)
                ? AfterWrite(() => ParseInput(cliAction, cliPath, cliCommand, host, PostWriteStdinWait))
                : Execute(cliAction, cliPath, cliCommand, host);
        });

        return command;
    }

    private static readonly HashSet<string> SearchTools = new(StringComparer.OrdinalIgnoreCase) { "glob", "grep", "agent" };

    // QUIRK(Codex): shell calls have come as Bash and as shell_command, and a name missing here or in the hook matcher is never guarded.
    private static readonly HashSet<string> ShellTools = new(StringComparer.OrdinalIgnoreCase)
        { "bash", "powershell", "shell_command", "exec", "local_shell", "unified_exec" };

    private static readonly HashSet<string> MutatingActions =
        new(StringComparer.OrdinalIgnoreCase) { "write", "edit", "delete" };

    private static readonly HashSet<string> MutatingTools =
        new(StringComparer.OrdinalIgnoreCase) { "apply_patch" };

    private static bool IsMutatingCall(string? action, string? toolName) =>
        (action != null && MutatingActions.Contains(action))
        || (toolName != null && MutatingTools.Contains(toolName));

    private static bool ShouldRouteToShellHandler(string? toolName, string? bashCommand)
    {
        if (toolName == null) return false;
        if (!ShellTools.Contains(toolName)) return false;
        return !string.IsNullOrEmpty(bashCommand);
    }

    private record struct GuardContext(
        string? FilePath, string? Action, string? BashCommand,
        string? ToolName, string? SessionId, string? SearchPath,
        bool HasCliArgs, string? AgentId, string? AgentType,
        IReadOnlyList<WriteTarget> WriteTargets, string? Cwd, string? HookEventName,
        string? Host, bool FromCodex, string? ToolCwd,
        IReadOnlyList<string>? CommandArgv, ShellDialect? EnvelopeDialect, bool InputTimedOut);

    private static GuardContext ParseInput(string? cliAction, string? cliPath, string? cliCommand, string? host,
        TimeSpan? stdinWait = null)
    {
        var hasCliArgs = cliAction != null || cliPath != null || cliCommand != null;
        string? filePath = null, action = null, bashCommand = null;
        string? toolName = null, sessionId = null, searchPath = null;
        string? agentId = null, agentType = null, cwd = null, hookEventName = null, toolCwd = null;
        var fromCodex = false;
        IReadOnlyList<WriteTarget> writeTargets = [];
        IReadOnlyList<string>? commandArgv = null;
        ShellDialect? envelopeDialect = null;

        var timedOut = false;
        if (!hasCliArgs && TryReadStdinJson(stdinWait ?? TimeSpan.FromMilliseconds(500), out var json, out timedOut) && json != null)
        {
            try
            {
                var hookInput = JsonSerializer.Deserialize(json, DydoDefaultJsonContext.Default.HookInput);
                if (hookInput != null)
                {
                    sessionId = hookInput.SessionId;
                    agentId = hookInput.AgentId;
                    agentType = hookInput.AgentType;
                    filePath = hookInput.GetFilePath();
                    action = hookInput.GetAction();
                    toolName = hookInput.ToolName?.ToLowerInvariant();
                    var envelope = hookInput.ToolInput?.CommandArgv is { } argv ? CommandPosition.Envelope(argv) : null;
                    bashCommand = envelope?.Text ?? hookInput.GetCommand();
                    envelopeDialect = envelope?.Dialect;
                    searchPath = hookInput.GetSearchPath();
                    writeTargets = hookInput.GetWriteTargets();
                    cwd = Blank(hookInput.Cwd);
                    toolCwd = ToolDirectory(Blank(hookInput.ToolInput?.Cwd) ?? Blank(hookInput.ToolInput?.Workdir), cwd);
                    commandArgv = hookInput.ToolInput?.CommandArgv;
                    hookEventName = hookInput.HookEventName;
                    fromCodex = hookInput.TurnId != null;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"WARNING: Failed to parse hook input: {ex.Message}");
                hookEventName = EventNameOf(json);
            }
        }

        if (toolName == null && cliCommand != null)
            toolName = "bash";

        return new GuardContext(
            filePath ?? cliPath,
            action ?? cliAction ?? "edit",
            bashCommand ?? cliCommand,
            toolName, sessionId, searchPath, hasCliArgs,
            agentId, agentType, writeTargets, cwd, hookEventName, host, fromCodex, toolCwd, commandArgv, envelopeDialect, timedOut);
    }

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

    private static string? Blank(string? directory) => string.IsNullOrWhiteSpace(directory) ? null : directory;

    private static string? ToolDirectory(string? toolCwd, string? sessionCwd) =>
        toolCwd == null || sessionCwd == null || Path.IsPathRooted(toolCwd)
            ? toolCwd
            : Path.GetFullPath(Path.Combine(sessionCwd, toolCwd));

    private static int Execute(string? cliAction, string? cliPath, string? cliCommand, string? host)
    {
        var stderr = Console.Error;
        var transcript = new StringWriter();
        Console.SetError(transcript);
        GuardContext ctx;
        int exitCode;
        try
        {
            ctx = ParseInput(cliAction, cliPath, cliCommand, host);
            var parsed = ctx;
            exitCode = IsPostToolUseHook(ctx) ? AfterWrite(() => parsed) : Evaluate(ctx);
        }
        finally
        {
            Console.SetError(stderr);
            stderr.Write(transcript.ToString());
        }

        return Conclude(ctx, exitCode, transcript.ToString());
    }

    private static int Evaluate(GuardContext ctx)
    {
        if (ctx.BashCommand is { Length: > BashCommandAnalyzer.MaxCommandLength })
        {
            Console.Error.WriteLine($"BLOCKED: {BashCommandAnalyzer.CommandLengthReason}");
            return ExitCodes.ToolError;
        }

        if (!ctx.HasCliArgs && string.IsNullOrEmpty(ctx.SessionId))
        {
            Console.Error.WriteLine(ctx.InputTimedOut
                ? "BLOCKED: The guard timed out waiting for hook input. Submit the same call again."
                : "BLOCKED: No session_id in hook input.");
            return ExitCodes.ToolError;
        }

        OffLimitsService offLimitsService;
        GuardEnv env;
        try
        {
            offLimitsService = new OffLimitsService();
            offLimitsService.LoadPatterns();
            env = GuardEnv.Load();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"BLOCKED: dydo guard could not initialize ({ex.Message}). If dydo.json is invalid, ask the user to repair it before retrying.");
            return ExitCodes.ToolError;
        }

        try
        {
            return Decide(ctx, offLimitsService, env);
        }
        catch (RegexMatchTimeoutException)
        {
            return RefuseComplexNudge();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"WARNING: dydo guard internal error, allowing tool call: {ex.Message}");
            return ExitCodes.Success;
        }
    }

    private static int Decide(GuardContext ctx, OffLimitsService offLimitsService, GuardEnv env)
    {
        var bashAnalyzer = new BashCommandAnalyzer(ExecutingShellOf(ctx));

        RunDailyValidationIfDue();

        var normalized = ctx with
        {
            FilePath = ResolveTraversal(ctx.FilePath),
            SearchPath = ResolveTraversal(ctx.SearchPath),
            WriteTargets = ResolvePatchTargets(ctx.WriteTargets, ctx.Cwd)
        };
        var sessionId = normalized.SessionId;
        var filePath = normalized.FilePath;
        var searchPath = normalized.SearchPath;

        if (!ctx.HasCliArgs && !string.IsNullOrEmpty(ctx.AgentId))
        {
            return HandleWorkerCall(normalized, filePath, searchPath, offLimitsService, bashAnalyzer, env);
        }

        var memoryWrite = BlockIfHostMemoryWrite(normalized, env);
        if (memoryWrite != null) return memoryWrite.Value;

        if (!string.IsNullOrEmpty(filePath) && env.Memory.Contains(filePath))
            return ExitCodes.Success;

        var routed = RouteToolLayers(normalized, offLimitsService, bashAnalyzer, env);
        if (routed != null) return routed.Value;

        return ExitCodes.Success;
    }

    private static int? RouteToolLayers(GuardContext context, OffLimitsService offLimitsService,
        IBashCommandAnalyzer bashAnalyzer, GuardEnv env)
    {
        var directory = ExecutionDirectory(context);
        if (!string.IsNullOrEmpty(context.FilePath))
        {
            var blocked = BlockIfPathOffLimits(context.FilePath, offLimitsService, directory);
            if (blocked != null) return blocked.Value;

            if (IsMutatingCall(context.Action, context.ToolName))
            {
                var protectedBlock = BlockIfPathProtected(context.FilePath, directory, offLimitsService);
                if (protectedBlock != null) return protectedBlock.Value;
            }
        }

        var patchBlock = BlockIfPatchTargetOffLimitsOrProtected(context, offLimitsService);
        if (patchBlock != null) return patchBlock.Value;

        var newFileNudge = CheckNewFileNudges(NewFileCandidates(context), context.Cwd, env);
        if (newFileNudge != null) return newFileNudge.Value;

        if (ShouldRouteToShellHandler(context.ToolName, context.BashCommand))
        {
            return HandleBashCommand(context, offLimitsService, bashAnalyzer, env);
        }

        if (context.ToolName != null && SearchTools.Contains(context.ToolName))
        {
            return HandleSearchTool(context.SearchPath, context.ToolName, directory, offLimitsService);
        }

        if (context.ToolName == "enterplanmode" || context.ToolName == "exitplanmode")
        {
            Console.Error.WriteLine("BLOCKED: Dydo agents don't use Claude Code's built-in plan mode.");
            Console.Error.WriteLine("  Use the wayfinder or implement skill and record the plan in the repository or Linear.");
            return ExitCodes.ToolError;
        }

        return null;
    }

    private static void RunDailyValidationIfDue()
    {
        try
        {
            var basePath = Environment.CurrentDirectory;
            var configService = new ConfigService();
            var configPath = configService.FindConfigFile(basePath);
            if (configPath == null)
                return;

            var projectRoot = Path.GetDirectoryName(configPath)!;
            var config = configService.LoadConfig(basePath);
            var dydoRoot = config == null
                ? null
                : Path.Combine(projectRoot, ConfigFileLocator.RootFolder(config.Structure.Root));
            var timestampPath = dydoRoot == null
                ? null
                : Path.Combine(dydoRoot, "_system", ".local", "last-validation");

            if (timestampPath != null && File.Exists(timestampPath))
            {
                var lastRun = File.GetLastWriteTimeUtc(timestampPath);
                if ((DateTime.UtcNow - lastRun).TotalHours < 24)
                    return;
            }

            var validator = new ValidationService();
            var issues = validator.ValidateSystem(projectRoot);

            if (issues.Count > 0)
            {
                Console.Error.WriteLine("Daily validation found issues:");
                foreach (var issue in issues)
                    Console.Error.WriteLine($"  [{issue.Severity}] {issue.File}: {issue.Message}");
                Console.Error.WriteLine("Run 'dydo validate' for full report.");
                Console.Error.WriteLine();
            }

            if (dydoRoot != null)
            {
                PathUtils.EnsureLocalDirExists(dydoRoot);
                File.WriteAllText(timestampPath!, DateTime.UtcNow.ToString("O"));
            }
        }
        catch
        {
        }
    }

}
