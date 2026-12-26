namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>The dangerous rules in the order they are tried, and the patterns the guard had before DYD-188.</summary>
public partial class BashCommandAnalyzer
{
    private static readonly Regex RecursiveDeleteRootRegex = new(@"rm\s+(-[a-zA-Z]*[rfRF][a-zA-Z]*\s+)+(\./|/|~|/\*)(\s+--[a-z-]+)*\s*($|;|&&|\|\||&|\|)", RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex RecursiveDeleteGlobRegex = new(@"rm\s+(-[a-zA-Z]*[rfRF][a-zA-Z]*\s+)+\*\s*($|;|&&|\|\||&|\|)", RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    // The two lookaheads require Recurse and Force anywhere after Remove-Item on its line.
    // Their witnesses and the target can occur in any of six orders. Only a final target may
    // cross a newline: both flags must precede the first newline, as in the original lookaheads.
    private const string RecurseWitness = @"-Recurse\b";
    private const string ForceWitness = @"-Force\b";
    private const string DeleteTarget = @"(?:\s[/~]|\s[A-Z]:\\)\s*(?:$|;|&&|\|\|)";
    private const string SameLineDeleteTarget = @"(?:[^\S\n][/~]|[^\S\n][A-Z]:\\)[^\S\n]*(?:$|;|&&|\|\|)";

    private static readonly Regex PowerShellRecursiveDeleteRegex = new(@"Remove-Item\b.*(?:"
        + RecurseWitness + ".*" + ForceWitness + ".*" + DeleteTarget + "|"
        + ForceWitness + ".*" + RecurseWitness + ".*" + DeleteTarget + "|"
        + RecurseWitness + ".*" + SameLineDeleteTarget + ".*" + ForceWitness + "|"
        + ForceWitness + ".*" + SameLineDeleteTarget + ".*" + RecurseWitness + "|"
        + SameLineDeleteTarget + ".*(?:" + RecurseWitness + ".*" + ForceWitness + "|"
        + ForceWitness + ".*" + RecurseWitness + "))", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    [GeneratedRegex(@":\s*\(\s*\)\s*\{\s*:\s*\|\s*:\s*&\s*\}\s*;\s*:", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex ForkBombClassicRegex();

    [GeneratedRegex(@"\.\s*/\s*\.:", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex ForkBombAltRegex();

    [GeneratedRegex(@">\s*/dev/(?:r?disk\d*|sd[a-z]|nvme\d|vd[a-z]|mmcblk\d)", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex DirectDiskWriteRegex();

    // The device name is (?!null(?:\s|$|['";&|)`]))[^\s'";&|]+ spelled out without the lookahead: one name
    // character other than n, or n, nu, nul or null going on to anything but null's ending (DYD-610).
    [GeneratedRegex(LinearCommandStart + @"dd\s+[^;&|\r\n]*\bof\s*=\s*['""]?/dev/(?:[^\s'"";&|n]|n(?:$|[^u]|u(?:$|[^l]|l(?:$|[^l]|l[^\s'"";&|)`]))))", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex DdDiskWriteRegex();

    // Kept unanchored on purpose: known disk targets block anywhere in the command text.
    private static readonly Regex DdKnownDiskWriteRegex = new(@"dd\s+.*of\s*=\s*/dev/(?:sd[a-z]|nvme\d|vd[a-z]|mmcblk\d)", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex Base64DecodePipeExecRegex = new(@"base64\s+(-d|--decode)[^|]*\|\s*(python[23]?|bash|sh|zsh|perl|ruby|node|pwsh|powershell)", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex CurlPipeShRegex = new(@"curl\s+[^|]*\|\s*(ba)?sh", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex WgetPipeShRegex = new(@"wget\s+[^|]*\|\s*(ba)?sh", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex WgetOutputPipeShRegex = new(@"wget\s+-O\s*-?\s+[^|]*\|\s*(ba)?sh", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex PowerShellIwrIexRegex = new(@"Invoke-WebRequest[^|]*\|\s*Invoke-Expression", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex PowerShellIwrIexShortRegex = new(@"iwr\s+[^|]*\|\s*iex", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    private static readonly Regex PowerShellDownloadStringRegex = new(@"DownloadString\s*\([^)]+\)[^|]*\|\s*(iex|Invoke-Expression)", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    [GeneratedRegex(@"eval\s+\$", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex EvalVariableRegex();

    [GeneratedRegex(@"history\s+-c", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex HistoryClearRegex();

    [GeneratedRegex(@">\s*~/\.bash_history|>\s*~/\.zsh_history", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex HistoryFileTruncateRegex();

    private static readonly Regex PowerShellHistoryDeleteRegex = new(@"Remove-Item.*ConsoleHost_history\.txt", LinearIgnoreCase, TimeSpan.FromMilliseconds(DangerousPatternTimeoutMs));

    [GeneratedRegex(@"setenforce\s+0", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex SelinuxDisableRegex();

    [GeneratedRegex(@"iptables\s+-F", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex FirewallFlushRegex();

    [GeneratedRegex(@"cat\s+/etc/shadow|head\s+/etc/shadow|tail\s+/etc/shadow", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex ShadowFileAccessRegex();

    // The old echo.*>> alternative only found writes this > alternative already matches, while
    // restarting its suffix scan at every echo made a long command quadratic.
    [GeneratedRegex(@">\s*/etc/passwd", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex PasswdModifyRegex();

    private static readonly (Func<string, bool> IsMatch, string Reason)[] DangerousPatterns =
    [
        (RecursiveDeleteRootRegex.IsMatch, "Recursive delete of root or home directory"),
        (RecursiveDeleteGlobRegex.IsMatch, "Recursive delete with dangerous glob pattern"),

        (PowerShellRecursiveDeleteRegex.IsMatch, "PowerShell recursive delete of root directory"),

        (ForkBombClassicRegex().IsMatch, "Fork bomb detected"),
        (ForkBombAltRegex().IsMatch, "Fork bomb variant detected"),

        (DirectDiskWriteRegex().IsMatch, "Direct disk write attempt"),
        (DdDiskWriteRegex().IsMatch, "Direct disk write via dd"),
        (DdKnownDiskWriteRegex.IsMatch, "Direct disk write via dd"),

        (Base64DecodePipeExecRegex.IsMatch, "Base64 decode piped to interpreter"),

        (CurlPipeShRegex.IsMatch, "Download and execute pattern (curl | sh)"),
        (WgetPipeShRegex.IsMatch, "Download and execute pattern (wget | sh)"),
        (WgetOutputPipeShRegex.IsMatch, "Download and execute pattern (wget -O | sh)"),

        (PowerShellIwrIexRegex.IsMatch, "Download and execute pattern (PowerShell IWR | IEX)"),
        (PowerShellIwrIexShortRegex.IsMatch, "Download and execute pattern (PowerShell iwr | iex)"),
        (PowerShellDownloadStringRegex.IsMatch, "Download and execute pattern (DownloadString | IEX)"),

        (EvalVariableRegex().IsMatch, "Eval of variable content"),

        (HistoryClearRegex().IsMatch, "History clearing detected"),
        (HistoryFileTruncateRegex().IsMatch, "History file truncation"),
        (PowerShellHistoryDeleteRegex.IsMatch, "PowerShell history deletion"),

        (SelinuxDisableRegex().IsMatch, "SELinux disable attempt"),
        (FirewallFlushRegex().IsMatch, "Firewall flush attempt"),

        (ShadowFileAccessRegex().IsMatch, "Shadow file access attempt"),
        (PasswdModifyRegex().IsMatch, "Password file modification attempt"),

        // David Ondrej's global command denylist, pinned in DYD-188.
        (OndrejRmRegex().IsMatch, "Deletion of system or home directory"),
        (OndrejDiskRegex().IsMatch, "Disk format or erase attempt"),
        (OndrejSudoRmRegex().IsMatch, "Privileged delete attempt"),
        (OndrejCurlPipeRegex().IsMatch, "Download and execute as shell"),
        (OndrejGitPushRegex().IsMatch, "Force push or remote branch deletion is blocked. Use dydo archive branch <name> or dydo archive worktree <path> for verified archive-before-delete."),
        (OndrejGitRecoveryRegex().IsMatch, "Git recovery history destruction"),
        (OndrejSystemPermissionsRegex().IsMatch, "System permission or ownership change"),
        (OndrejGhDeleteRegex().IsMatch, "Destructive GitHub operation"),
        (OndrejGhApiDeleteRegex().IsMatch, "GitHub API delete operation"),
        (OndrejGhVisibilityRegex().IsMatch, "GitHub repository visibility change"),
        (OndrejGhTokenRegex().IsMatch, "GitHub authentication token access"),
        (OndrejPasswordCliRegex().IsMatch, "Password manager access"),
        (RunsPasswordStore, "Password store access"),
        (OndrejOpRegex().IsMatch, "1Password secret access"),
        (OndrejKeychainRegex().IsMatch, "Keychain password access"),
        (OndrejGpgSecretRegex().IsMatch, "GPG secret key export"),
        (OndrejPasswordStorePathRegex().IsMatch, "Password store path access"),
        (OndrejPasswordAppRegex().IsMatch, "Password manager application access"),

        // Raw worktree removal - dydo clean archives uncommitted work and never follows a link.
        (ForcedWorktreeRemoveRegex().IsMatch, WorktreeRemovalReason),
        (RunsDestructiveGit, "Destructive Git deletion is blocked. Use dydo archive branch <name> or dydo archive worktree <path>; list and restore use dydo archive too."),
        (IsRecursiveWorktreeDelete, WorktreeRemovalReason),

        (InlineInterpreterRegex().IsMatch, "Inline interpreter execution bypasses file operation analysis. Write a script file instead."),
        (RunsPythonFromStdin, "Python program on stdin bypasses file operation analysis, as python -c does. "
            + "Change files with the file tools or write a script file; a change to a protected file goes to the user."),
    ];
}
