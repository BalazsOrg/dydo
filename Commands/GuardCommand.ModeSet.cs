namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;

public static partial class GuardCommand
{
    internal const string ClaudeHost = ClaudeGuardWiring.Host;

    private static readonly HashSet<string> CodexShellToolNames =
        new(StringComparer.OrdinalIgnoreCase) { "shell_command", "exec", "local_shell", "unified_exec" };

    private static readonly NudgeConfig ModeSetNudge = new()
    {
        Pattern = LooseModeSetRegex().ToString(),
        Severity = "warn",
        Message = "dydo mode set changes the mode of every agent on this machine. Run this only if you are "
            + "the chief of staff readying overnight mode or ending it; otherwise stop."
    };

    private static ShellDialect ExecutingShellOf(GuardContext ctx) =>
        ctx.HasCliArgs
            ? ShellDialect.Unknown
            : ExecutingShell(ctx.ToolName, ctx.Host, ctx.FromCodex, OperatingSystem.IsWindows(),
                Environment.GetEnvironmentVariable("SHELL"));

    internal static ShellDialect ExecutingShell(string? toolName, string? host, bool fromCodex, bool windows, string? userShell)
    {
        if (string.Equals(toolName, "powershell", StringComparison.OrdinalIgnoreCase))
            return ShellDialect.PowerShell;
        var bash = string.Equals(toolName, "bash", StringComparison.OrdinalIgnoreCase);
        if ((fromCodex && bash) || (toolName != null && CodexShellToolNames.Contains(toolName)))
            return windows || IsPowerShell(userShell) ? ShellDialect.PowerShell : ShellDialect.Posix;
        return bash && (host == ClaudeHost || !windows) ? ShellDialect.Posix : ShellDialect.Unknown;
    }

    private static bool IsPowerShell(string? shellPath) =>
        Path.GetFileNameWithoutExtension(shellPath ?? "").ToLowerInvariant() is "pwsh" or "powershell";

    private static bool IsModeSet(string command, ShellDialect shell) =>
        RunsDydo(command, DydoInvocationScanner.Find(command, shell), words => words.Count >= 2
            && string.Equals(words[0], "mode", StringComparison.OrdinalIgnoreCase)
            && string.Equals(words[1], "set", StringComparison.OrdinalIgnoreCase), LooseModeSetRegex());

    private static bool RunsDydo(string command, DydoInvocationScanner.Scan scan, Func<IReadOnlyList<string>, bool> invocation, Regex loose) =>
        scan.Invocations.Any(invocation) || (scan.Uncertain && loose.IsMatch(NormaliseForDydoScan(command)));

    [GeneratedRegex(@"\bdydo\b[\s\S]*?\bmode\b\W*\bset\b[^;&|)}\r\n]*", RegexOptions.IgnoreCase)]
    private static partial Regex LooseModeSetRegex();
}
