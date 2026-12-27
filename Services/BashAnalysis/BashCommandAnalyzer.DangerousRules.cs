namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>The dangerous rules in the order they are tried, and the patterns the guard had before DYD-188.</summary>
public partial class BashCommandAnalyzer
{
    [GeneratedRegex(@"rm\s+(-[a-zA-Z]*[rfRF][a-zA-Z]*\s+)+(\./|/|~|/\*)(\s+--[a-z-]+)*\s*($|;|&&|\|\||&|\|)", RegexOptions.NonBacktracking, DangerousPatternTimeoutMs)]
    private static partial Regex RecursiveDeleteRootRegex();

    [GeneratedRegex(@"rm\s+(-[a-zA-Z]*[rfRF][a-zA-Z]*\s+)+\*\s*($|;|&&|\|\||&|\|)", RegexOptions.NonBacktracking, DangerousPatternTimeoutMs)]
    private static partial Regex RecursiveDeleteGlobRegex();

    // The two lookaheads require Recurse and Force anywhere after Remove-Item on its line.
    // Their witnesses and the target can occur in any of six orders. Only a final target may
    // cross a newline: both flags must precede the first newline, as in the original lookaheads.
    private const string RecurseWitness = @"-Recurse\b";
    private const string ForceWitness = @"-Force\b";
    private const string DeleteTarget = @"(?:\s[/~]|\s[A-Z]:\\)\s*(?:$|;|&&|\|\|)";
    private const string SameLineDeleteTarget = @"(?:[^\S\n][/~]|[^\S\n][A-Z]:\\)[^\S\n]*(?:$|;|&&|\|\|)";

    [GeneratedRegex(@"Remove-Item\b.*(?:"
        + RecurseWitness + ".*" + ForceWitness + ".*" + DeleteTarget + "|"
        + ForceWitness + ".*" + RecurseWitness + ".*" + DeleteTarget + "|"
        + RecurseWitness + ".*" + SameLineDeleteTarget + ".*" + ForceWitness + "|"
        + ForceWitness + ".*" + SameLineDeleteTarget + ".*" + RecurseWitness + "|"
        + SameLineDeleteTarget + ".*(?:" + RecurseWitness + ".*" + ForceWitness + "|"
        + ForceWitness + ".*" + RecurseWitness + "))", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex PowerShellRecursiveDeleteRegex();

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
    [GeneratedRegex(@"dd\s+.*of\s*=\s*/dev/(?:sd[a-z]|nvme\d|vd[a-z]|mmcblk\d)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex DdKnownDiskWriteRegex();

    [GeneratedRegex(@"base64\s+(-d|--decode)[^|]*\|\s*(python[23]?|bash|sh|zsh|perl|ruby|node|pwsh|powershell)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex Base64DecodePipeExecRegex();

    [GeneratedRegex(@"curl\s+[^|]*\|\s*(ba)?sh", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex CurlPipeShRegex();

    [GeneratedRegex(@"wget\s+[^|]*\|\s*(ba)?sh", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex WgetPipeShRegex();

    [GeneratedRegex(@"wget\s+-O\s*-?\s+[^|]*\|\s*(ba)?sh", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex WgetOutputPipeShRegex();

    [GeneratedRegex(@"Invoke-WebRequest[^|]*\|\s*Invoke-Expression", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex PowerShellIwrIexRegex();

    [GeneratedRegex(@"iwr\s+[^|]*\|\s*iex", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex PowerShellIwrIexShortRegex();

    [GeneratedRegex(@"DownloadString\s*\([^)]+\)[^|]*\|\s*(iex|Invoke-Expression)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex PowerShellDownloadStringRegex();

    [GeneratedRegex(@"eval\s+\$", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex EvalVariableRegex();

    [GeneratedRegex(@"history\s+-c", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex HistoryClearRegex();

    [GeneratedRegex(@">\s*~/\.bash_history|>\s*~/\.zsh_history", RegexOptions.None, DangerousPatternTimeoutMs)]
    private static partial Regex HistoryFileTruncateRegex();

    [GeneratedRegex(@"Remove-Item.*ConsoleHost_history\.txt", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex PowerShellHistoryDeleteRegex();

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

    /// <summary>
    /// One dangerous rule. <paramref name="Pattern"/> is the pattern every match of the rule needs a match
    /// of, and <paramref name="Required"/> what that pattern needs (<see cref="RequiredText"/>); a rule
    /// without them always runs.
    /// </summary>
    internal sealed record DangerousRule(Func<string, bool> IsMatch, string Reason, Func<Regex>? Pattern, string[][] Required);

    // For a rule whose pattern is built at run time: it is neither built nor run for a command that lacks
    // what it needs. Pass the pattern's method, not its result, which would build it with the table.
    private static DangerousRule Needs(string[][] required, Func<Regex> pattern, string reason, Func<string, bool>? isMatch = null) =>
        new(isMatch ?? (command => pattern().IsMatch(command)), reason, pattern, required);

    // For a rule whose code the regex generator emits, or that checks the command itself first.
    private static DangerousRule Always(Func<string, bool> isMatch, string reason) => new(isMatch, reason, null, []);

    internal static readonly DangerousRule[] DangerousRules =
    [
        Needs([["rm"], ["-"]], RecursiveDeleteRootRegex, "Recursive delete of root or home directory"),
        Needs([["rm"], ["*"]], RecursiveDeleteGlobRegex, "Recursive delete with dangerous glob pattern"),

        Needs([["Remove-Item"]], PowerShellRecursiveDeleteRegex, "PowerShell recursive delete of root directory"),

        Always(ForkBombClassicRegex().IsMatch, "Fork bomb detected"),
        Always(ForkBombAltRegex().IsMatch, "Fork bomb variant detected"),

        Always(DirectDiskWriteRegex().IsMatch, "Direct disk write attempt"),
        Needs([["dd"], ["/dev/"]], DdDiskWriteRegex, "Direct disk write via dd"),
        Needs([["dd"], ["/dev/"]], DdKnownDiskWriteRegex, "Direct disk write via dd"),

        Needs([["base64"], ["|"]], Base64DecodePipeExecRegex, "Base64 decode piped to interpreter"),

        Needs([["curl"], ["|"]], CurlPipeShRegex, "Download and execute pattern (curl | sh)"),
        Needs([["wget"], ["|"]], WgetPipeShRegex, "Download and execute pattern (wget | sh)"),
        Needs([["wget"], ["|"]], WgetOutputPipeShRegex, "Download and execute pattern (wget -O | sh)"),

        Needs([["Invoke-WebRequest"]], PowerShellIwrIexRegex, "Download and execute pattern (PowerShell IWR | IEX)"),
        Needs([["iwr"], ["iex"]], PowerShellIwrIexShortRegex, "Download and execute pattern (PowerShell iwr | iex)"),
        Needs([["DownloadString"]], PowerShellDownloadStringRegex, "Download and execute pattern (DownloadString | IEX)"),

        Always(EvalVariableRegex().IsMatch, "Eval of variable content"),

        Always(HistoryClearRegex().IsMatch, "History clearing detected"),
        Always(HistoryFileTruncateRegex().IsMatch, "History file truncation"),
        Needs([["ConsoleHost_history"]], PowerShellHistoryDeleteRegex, "PowerShell history deletion"),

        Always(SelinuxDisableRegex().IsMatch, "SELinux disable attempt"),
        Always(FirewallFlushRegex().IsMatch, "Firewall flush attempt"),

        Always(ShadowFileAccessRegex().IsMatch, "Shadow file access attempt"),
        Always(PasswdModifyRegex().IsMatch, "Password file modification attempt"),

        // David Ondrej's global command denylist, pinned in DYD-188.
        Needs([["rm"], ["/", "~", "HOME", "--no-preserve-root"]], OndrejRmRegex, "Deletion of system or home directory"),
        Needs([["mkfs", "diskutil", "/dev/disk", "/dev/rdisk", "/dev/sd", "/dev/nvme"]], OndrejDiskRegex, "Disk format or erase attempt"),
        Needs([["sudo"], ["rm"]], OndrejSudoRmRegex, "Privileged delete attempt"),
        Needs([["curl", "wget"], ["|"]], OndrejCurlPipeRegex, "Download and execute as shell"),
        Needs([["git"], ["push"], ["-f", "-d", "+", ":"]], OndrejGitPushRegex, "Force push or remote branch deletion is blocked. Use dydo archive branch <name> or dydo archive worktree <path> for verified archive-before-delete."),
        Needs([["git"], ["--expire", "--prune"]], OndrejGitRecoveryRegex, "Git recovery history destruction"),
        Needs([["chmod", "chown"]], OndrejSystemPermissionsRegex, "System permission or ownership change"),
        Needs([["gh"], ["delete"]], OndrejGhDeleteRegex, "Destructive GitHub operation"),
        Needs([["gh"], ["api"], ["delete"]], OndrejGhApiDeleteRegex, "GitHub API delete operation"),
        Needs([["--visibility"]], OndrejGhVisibilityRegex, "GitHub repository visibility change"),
        Needs([["auth"], ["token"]], OndrejGhTokenRegex, "GitHub authentication token access"),
        Needs([["bw", "lpass", "keepassxc-cli", "nordpass"]], OndrejPasswordCliRegex, "Password manager access"),
        Always(RunsPasswordStore, "Password store access"),
        Needs([["op"], ["read", "run", "inject", "item", "document", "vault", "connect", "service-account", "events-api", "signin"]], OndrejOpRegex, "1Password secret access"),
        Needs([["find-generic-password", "find-internet-password", "dump-keychain"]], OndrejKeychainRegex, "Keychain password access"),
        Always(OndrejGpgSecretRegex().IsMatch, "GPG secret key export"),
        Always(OndrejPasswordStorePathRegex().IsMatch, "Password store path access"),
        Needs([["1Password", "Bitwarden", "NordPass", "KeePass", "lastpass"]], OndrejPasswordAppRegex, "Password manager application access"),

        // Raw worktree removal - dydo clean archives uncommitted work and never follows a link.
        Needs([["worktree"], ["remove"]], ForcedWorktreeRemoveRegex, WorktreeRemovalReason),
        Always(RunsDestructiveGit, "Destructive Git deletion is blocked. Use dydo archive branch <name> or dydo archive worktree <path>; list and restore use dydo archive too."),
        Needs([["worktrees"]], WorktreeArgumentRegex, WorktreeRemovalReason, IsRecursiveWorktreeDelete),

        Always(InlineInterpreterRegex().IsMatch, "Inline interpreter execution bypasses file operation analysis. Write a script file instead."),
        Always(RunsPythonFromStdin, "Python program on stdin bypasses file operation analysis, as python -c does. "
            + "Change files with the file tools or write a script file; a change to a protected file goes to the user."),
    ];
}
