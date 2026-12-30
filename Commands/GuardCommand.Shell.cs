namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    /// <summary>
    /// Dangerous-pattern and nudge checks run for every shell command, dydo invocations included,
    /// so a security-critical nudge cannot be bypassed by prefixing a dydo call (DR-041). Every hard
    /// block runs before any warn nudge, so a refused call neither arms nor spends a warn's once-only
    /// marker and the refusal repeats on every try (DYD-386).
    /// </summary>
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
        // The lift's own reading: a Codex argv envelope in the shell it names, and the command
        // strings ssh and watch run.
        var scan = DydoInvocationScanner.Find(command, ctx.EnvelopeDialect ?? shell, throughWrappers: true);
        var nudgeMatching = new NudgeMatching(command, shell);
        // Each gh pr create's own body file, read once however many nudge checks ask (DYD-639).
        var prBodies = new Dictionary<int, string?>();
        string? PrBody(int launch) => prBodies.TryGetValue(launch, out var body)
            ? body
            : prBodies[launch] = PrBodyAt(command, launch, ctx.ToolCwd ?? ctx.Cwd, shell, env, offLimitsService);

        // dydo commands skip the cd-chain coaching (they are never a needless cd compound).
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

    // Where a shell call runs, so a relative path in it names what the shell would open: Codex's
    // per-call workdir, else the host's cwd, else this process's.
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

    // The auto-approval coaching block. It never prints the rest of the command: run where the agent stands, that
    // acts on another folder, and an agent does what the guard says (DYD-4422).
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

    /// <summary>
    /// One shell file operation against host memory and the tiers, which match <c>op.Path</c> as
    /// written. A lift reads it from <paramref name="directory"/>, where the shell runs, both to ask the
    /// right repository's lift and to refuse a lift record's folder, and a copy, link or move into the
    /// git dir that holds it.
    /// </summary>
    internal static int? CheckBashFileOperation(
        FileOperation op, string directory, OffLimitsService offLimitsService, HostMemoryFolders memory)
    {
        // DR 055: a shell op that can change a host memory file is blocked; reading one is not,
        // and a copy only reads its sources (`cp <memory>/MEMORY.md notes.md`).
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

        // Anything that is not a read of op.Path can leave different bytes or different
        // permissions there: writes, deletes, moves, copies, chmod/chown/takeown. Stated as an
        // exclusion so a future op type is guarded by default instead of silently exempt, and
        // because the analyzer tags a copy's source and destination alike - `cp <protected>
        // elsewhere` is blocked too. Conservative on purpose: the content stays readable through
        // Read, cat and head. Execute names a binary to run, not a file to change.
        if (op.Type is not (FileOperationType.Read or FileOperationType.Execute))
            return BlockIfLiftRecordContainer(op, directory)
                ?? BlockIfPathProtected(op.Path, directory, offLimitsService, $"{op.Type} via {op.Command}");

        return null;
    }

    /// <summary>
    /// Collapses '.'/'..' segments lexically so no traversal sequence
    /// ('.../memory/../../secret') can slip past a path-based guard check (off-limits,
    /// host memory). Pure normalization - no filesystem or worktree remapping.
    /// </summary>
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
            // KeyAvailable throws InvalidOperationException when stdin is redirected.
            _ = Console.KeyAvailable;
            return false;
        }
        catch (InvalidOperationException)
        {
            // Stdin is redirected - read with a timeout to avoid blocking forever
            // if the pipe is open but has no data (e.g., chained commands)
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

    /// <summary>
    /// Returns the first word a sub-agent may not pass to dydo, or null when the command is allowed.
    /// A command <see cref="IsDydoCommand"/> does not match is allowed. A matched command is allowed
    /// only when every dydo token in it that is followed by a word is followed by an allowed word; a
    /// bare dydo prints help. The token matches anywhere, case-insensitively, with an optional
    /// .exe/.cmd/.ps1/.bat suffix; dydo followed by a letter, digit, '.', '-' or '/' is part of a
    /// longer word or a path (dydo/guides, dydo.json) and is skipped. A matched line therefore blocks
    /// a dydo directory given as its own word, such as dydo check dydo src.
    /// </summary>
    internal static string? FindWorkerBlockedDydoCommand(string command) =>
        DydoWords(command).FirstOrDefault(word => !WorkerAllowedDydoWords.Contains(word));

    /// <summary>
    /// Every word the worker-lane scan reads after a dydo token in <paramref name="command"/>, in order;
    /// none when <see cref="IsDydoCommand"/> does not match it.
    /// </summary>
    internal static IEnumerable<string> DydoWords(string command)
    {
        if (!IsDydoCommand(command))
            return [];

        return DydoTokenRegex().Matches(NormaliseForDydoScan(command))
            .Select(token => token.Groups["word"].Value)
            .Where(word => word.Length > 0);
    }

    /// <summary>
    /// The command as the shell reads its words: backslash-newline and backtick-newline
    /// continuations deleted, then quotes, backslashes, backticks and carets, so d"y"do, d\ydo and
    /// `dydo init` read as dydo.
    /// </summary>
    private static string NormaliseForDydoScan(string command) =>
        WorkerScanStripRegex().Replace(JoinLineContinuations(command), "");

    /// <summary>
    /// <paramref name="text"/> with every backslash-newline and backtick-newline continuation deleted,
    /// as the shell joins the lines.
    /// </summary>
    internal static string JoinLineContinuations(string text) =>
        LineContinuationRegex().Replace(text, "");

    [GeneratedRegex(@"[\\`]\r?\n")]
    private static partial Regex LineContinuationRegex();

    [GeneratedRegex(@"[""'\\`^]")]
    private static partial Regex WorkerScanStripRegex();

    // dydo, then the word after any whitespace but a line break, or brace-expansion commas, up to
    // whitespace or a terminator. \s is Unicode-aware on both sides, so form feed, vertical tab, NBSP,
    // U+2003 and NEL separate dydo from its word exactly as PowerShell treats them.
    [GeneratedRegex(@"dydo(?:\.(?:exe|cmd|ps1|bat))?(?![\w.\-/])(?:[^\S\r\n]|,)*(?<word>[^\s;&|)}]*)", RegexOptions.IgnoreCase)]
    private static partial Regex DydoTokenRegex();

    internal static bool IsDydoCommand(string command)
    {
        return DydoCommandRegex().IsMatch(command);
    }

    [GeneratedRegex(@"(?:^|[;&|]\s*)(?:\./)?dydo\s", RegexOptions.IgnoreCase)]
    private static partial Regex DydoCommandRegex();
}
