namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    private static int HandleBashCommand(
        GuardContext ctx,
        OffLimitsService offLimitsService,
        IBashCommandAnalyzer bashAnalyzer,
        GuardEnv env,
        bool isWorker = false)
    {
        var command = ctx.BashCommand!;
        var isDydo = IsDydoCommand(command) && !string.IsNullOrEmpty(ctx.SessionId);

        var shell = ExecutingShellOf(ctx);
        var directory = ExecutionDirectory(ctx);
        var scan = DydoInvocationScanner.Find(command, ctx.EnvelopeDialect ?? shell, throughWrappers: true);
        var nudgeMatching = new NudgeMatching(command, shell);
        var prBodies = new Dictionary<int, string?>();
        string? PrBody(int launch) => prBodies.TryGetValue(launch, out var body)
            ? body
            : prBodies[launch] = PrBodyAt(command, launch, ctx.ToolCwd ?? ctx.Cwd, shell, env, offLimitsService);

        var hardBlock = BlockIfGuardLift(command, scan)
            ?? BlockIfGitNamesLiftRecord(scan, directory)
            ?? (isDydo && isWorker ? BlockIfWorkerDydoCommand(command) : null)
            ?? BlockIfDangerous(command, bashAnalyzer)
            ?? BlockIfMergeRoute(command, ctx.CommandArgv, ctx.ToolCwd ?? ctx.Cwd, shell, env)
            ?? CheckBlockNudges(command, env, shell, PrBody, nudgeMatching)
            ?? CheckPrReady(command, ctx.CommandArgv, ctx.ToolCwd ?? ctx.Cwd, shell, env)
            ?? (isDydo ? null : BlockIfCdChain(command, bashAnalyzer))
            ?? AnalyzeAndCheckBashOperations(command, directory, offLimitsService, bashAnalyzer, env.Memory);
        if (hardBlock != null) return hardBlock.Value;

        return CheckWarnNudges(command, env, IsModeSet(command, shell), shell, PrBody, nudgeMatching) ?? ExitCodes.Success;
    }

    private static string ExecutionDirectory(GuardContext ctx) =>
        ctx.ToolCwd ?? ctx.Cwd ?? Environment.CurrentDirectory;

    private static int? BlockIfWorkerDydoCommand(string command)
    {
        var workerBlocked = FindWorkerBlockedDydoCommand(command);
        if (workerBlocked == null)
            return null;

        foreach (var line in WorkerRefusalLines(workerBlocked))
            Console.Error.WriteLine(line);
        return ExitCodes.ToolError;
    }

    private static int? BlockIfDangerous(string command, IBashCommandAnalyzer bashAnalyzer)
    {
        var (isDangerous, dangerReason) = bashAnalyzer.CheckDangerousPatterns(command);
        if (!isDangerous)
            return null;

        if (dangerReason == BashCommandAnalyzer.CheckTimeout)
            return RefuseDangerousCheckTimeout();

        Console.Error.WriteLine("BLOCKED: Dangerous command pattern detected.");
        Console.Error.WriteLine($"  Reason: {BashCommandAnalyzer.RefusalText(command, dangerReason)}");
        Console.Error.WriteLine($"  Command: {TruncateCommand(command)}");
        return ExitCodes.ToolError;
    }

    private static int? BlockIfCdChain(string command, IBashCommandAnalyzer bashAnalyzer)
    {
        var (isCdChain, folder, _) = bashAnalyzer.DetectNeedlessCd(command);
        if (!isCdChain)
            return null;

        Console.Error.WriteLine("BLOCKED: Don't chain cd / Set-Location with other commands - it breaks auto-approval for whitelisted commands.");
        Console.Error.WriteLine($"  The rest of this command is meant for {folder}: don't run it from the folder you are in now.");
        Console.Error.WriteLine("  Name that folder to the command itself: a full path, the program's own folder option (git -C), or your shell tool's working directory.");
        Console.Error.WriteLine("  Or run the cd separately, then pwd to see that it held, and only then the rest. Codex and sub-agents start every call in their old folder again.");
        return ExitCodes.ToolError;
    }

    private static int RefuseDangerousCheckTimeout()
    {
        Console.Error.WriteLine($"BLOCKED: {BashCommandAnalyzer.CheckTimeout}");
        return ExitCodes.ToolError;
    }

    private static int? AnalyzeAndCheckBashOperations(
        string command, string directory, OffLimitsService offLimitsService, IBashCommandAnalyzer bashAnalyzer,
        HostMemoryFolders memory)
    {
        var analysis = bashAnalyzer.Analyze(command);
        if (analysis.DangerousPatternReason == BashCommandAnalyzer.CheckTimeout)
            return RefuseDangerousCheckTimeout();

        foreach (var warning in analysis.Warnings)
            Console.Error.WriteLine($"WARNING: {warning}");

        if (analysis.HasBypassAttempt && analysis.Operations.Any(op =>
            op.Type is FileOperationType.Write or FileOperationType.Delete
            or FileOperationType.Move or FileOperationType.Copy
            or FileOperationType.PermissionChange))
        {
            Console.Error.WriteLine("BLOCKED: The guard cannot verify writes with the bypass patterns listed above.");
            if (analysis.HasCommandLineBreak)
            {
                Console.Error.WriteLine("  If this is one command, remove the line continuation and keep the command on one line.");
                Console.Error.WriteLine("  Submit separate commands individually or join dependent commands with &&. Use the editor for multiline scripts.");
            }
            if (!analysis.HasCommandLineBreak || analysis.Warnings.Count > 1)
                Console.Error.WriteLine("  Use literal paths for writes and separate them from expansions.");
            if (command.Contains('>'))
                Console.Error.WriteLine("  The guard treats > as a possible redirection, even in a comparison.");
            return ExitCodes.ToolError;
        }

        foreach (var op in analysis.Operations)
        {
            var blocked = CheckBashFileOperation(op, directory, offLimitsService, memory);
            if (blocked != null) return blocked.Value;
        }

        return null;
    }

    internal static int? CheckBashFileOperation(
        FileOperation op, string directory, OffLimitsService offLimitsService, HostMemoryFolders memory)
    {
        if (memory.Contains(op.Path))
            return op.Type is FileOperationType.Read or FileOperationType.Execute || op.IsCopySource
                ? null
                : ReportHostMemoryWrite(op.Path, $"{op.Type} via {op.Command}");

        var offLimitsPattern = offLimitsService.IsPathOffLimits(op.Path) ?? LiftRecordPattern(op.Path, directory);
        if (offLimitsPattern != null)
        {
            Console.Error.WriteLine("BLOCKED: Command references off-limits path.");
            Console.Error.WriteLine($"  Path: {op.Path}");
            Console.Error.WriteLine($"  Pattern: {offLimitsPattern}");
            Console.Error.WriteLine($"  Detected: {op.Type} via {op.Command}");
            return ExitCodes.ToolError;
        }

        if (op.Type is not (FileOperationType.Read or FileOperationType.Execute))
            return BlockIfLiftRecordContainer(op, directory)
                ?? BlockIfPathProtected(op.Path, directory, offLimitsService, $"{op.Type} via {op.Command}");

        return null;
    }

    internal static string? ResolveTraversal(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        return PathUtils.CollapseRelativeSegments(path);
    }

    internal static string TruncateCommand(string command)
    {
        const int maxLength = 100;
        if (command.Length <= maxLength)
            return command;
        return command[..maxLength] + "...";
    }

    private static bool TryReadStdinJson(TimeSpan wait, out string? json, out bool timedOut)
    {
        json = null;
        timedOut = false;
        try
        {
            _ = Console.KeyAvailable;
            return false;
        }
        catch (InvalidOperationException)
        {
            var readTask = Task.Run(() => Console.In.ReadToEnd());
            if (readTask.Wait(wait))
            {
                json = readTask.Result;
                return !string.IsNullOrWhiteSpace(json);
            }
            timedOut = true;
            return false;
        }
    }

    internal static string? FindWorkerBlockedDydoCommand(string command) =>
        DydoWords(command).FirstOrDefault(word => !WorkerAllowedDydoWords.Contains(word));

    internal static IEnumerable<string> DydoWords(string command)
    {
        if (!IsDydoCommand(command))
            return [];

        return DydoTokenRegex().Matches(NormaliseForDydoScan(command))
            .Select(token => token.Groups["word"].Value)
            .Where(word => word.Length > 0);
    }

    private static string NormaliseForDydoScan(string command) =>
        WorkerScanStripRegex().Replace(JoinLineContinuations(command), "");

    internal static string JoinLineContinuations(string text) =>
        LineContinuationRegex().Replace(text, "");

    [GeneratedRegex(@"[\\`]\r?\n")]
    private static partial Regex LineContinuationRegex();

    [GeneratedRegex(@"[""'\\`^]")]
    private static partial Regex WorkerScanStripRegex();

    [GeneratedRegex(@"dydo(?:\.(?:exe|cmd|ps1|bat))?(?![\w.\-/])(?:[^\S\r\n]|,)*(?<word>[^\s;&|)}]*)", RegexOptions.IgnoreCase)]
    private static partial Regex DydoTokenRegex();

    internal static bool IsDydoCommand(string command)
    {
        return DydoCommandRegex().IsMatch(command);
    }

    [GeneratedRegex(@"(?:^|[;&|]\s*)(?:\./)?dydo\s", RegexOptions.IgnoreCase)]
    private static partial Regex DydoCommandRegex();
}
