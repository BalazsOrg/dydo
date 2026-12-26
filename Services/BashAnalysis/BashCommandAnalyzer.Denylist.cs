namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>The command-shaped denylist patterns (DYD-188) and what they share.</summary>
public partial class BashCommandAnalyzer
{
    // Upstream's anchor for the command-shaped denylist entries: a command name starts at the beginning
    // or after whitespace or a shell separator, so wrappers, launchers, assignments and keywords need no
    // list. A quote opens a command only after a shell -c flag or an ssh remote command. An optional
    // path prefix follows (/usr/bin/dd). Names inside quoted prose after whitespace match too: fail closed.
    private const string CommandContext = @"^|[\s;&|(){}`!\\]|\s-[a-zA-Z]*c\s*['""]|\bssh\s[^;&|'""]*['""]";
    private const string CommandPath = @"(?:[^\s;&|'""`()]*/)?";

    // Every command-shaped rule matches with NonBacktracking (DYD-610). As a lookbehind tried at every
    // start, the context and the path scan after it cost each position the rest of a run of { } ! or \,
    // and a body that scans the rest of the command after each command word is quadratic in a repeated
    // word; coverage instrumentation of generated matchers multiplied both past the budget.
    // NonBacktracking matches in linear time, but has no lookarounds, so its patterns consume the
    // context, and a trailing end context, instead; for IsMatch that is equivalent.
    private const string LinearCommandStart = "(?:" + CommandContext + ")" + CommandPath;

    // The generator emits no code for NonBacktracking, only a Regex built when the rule is first used,
    // which would fold case by the culture of that moment: Turkish and Azeri pair I with ı and i with İ,
    // so `ri` would miss RI. Generated matchers fold case invariantly; these rules must too.
    private const RegexOptions LinearIgnoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

    private const int DangerousPatternTimeoutMs = 250;
    private const string TooComplex = "Command too complex to verify safely";
    internal const int MaxCommandLength = 1_048_576;
    internal const string CommandLengthReason = TooComplex + ": command length exceeds limit of 1048576 characters";

    // A command word ends at whitespace, the end, a quote or backtick closing a -c string or substitution, or a separator.
    private const string CommandEndContext = @"\s|$|['""`);&|]";
    private const string LinearCommandEnd = "(?:" + CommandEndContext + ")";

    [GeneratedRegex(LinearCommandStart + @"rm\s+(?:(?:-[a-zA-Z]+|--[a-z-]+)\s+)*(?:['"" ]?/(?:Users(?:/[^/\s'"";&|]+)?/?|\*|)|['"" ]?(?:~|\$HOME|\$\{HOME\})(?:/\*)?/?|[^;&|]*--no-preserve-root)(?:['""\s]|$|[;&|])", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejRmRegex();

    [GeneratedRegex(LinearCommandStart + @"(?:mkfs(?:\.[a-z0-9]+)?" + LinearCommandEnd + @"|diskutil\s+(?:erase\w*|partitionDisk|zeroDisk|secureErase|apfs\s+(?:delete|erase)\w*)" + LinearCommandEnd + @")|>\s*/dev/(?:r?disk\d*|sd[a-z]|nvme\d+)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejDiskRegex();

    // Every sudo inside a chain of option arguments is also a command start, and each backtracking restart
    // rescans the rest of the chain: quadratic in its length. NonBacktracking matches in linear time.
    [GeneratedRegex(LinearCommandStart + @"sudo(?:\s+-[a-zA-Z-]*(?:=[^\s;&|]*|\s+[^-\s;&|][^\s;&|]*)?)*\s+rm(?:" + CommandEndContext + ")", RegexOptions.NonBacktracking, DangerousPatternTimeoutMs)]
    private static partial Regex OndrejSudoRmRegex();

    [GeneratedRegex(LinearCommandStart + @"(?:curl|wget)\s+[^;&|]*\|\s*(?:sudo\s+)?(?:ba|z|da)?sh" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejCurlPipeRegex();

    // After push, its end context and the rest of the command were (?=end)[^;&|\r\n]*\s...: a first character
    // the rest takes is one of the end characters it can hold, or the rest is empty and its \s ends push (DYD-610).
    [GeneratedRegex(LinearCommandStart + @"git\s+push(?:(?:[^\S\r\n]|['""`)])[^;&|\r\n]*)?(?:\s(?:-f|--force|--delete|-d)" + LinearCommandEnd + @"|\s\+[a-z0-9._/-]|\s:[a-z0-9._/-])", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejGitPushRegex();

    [GeneratedRegex(LinearCommandStart + @"git\s+(?:reflog\s+expire\b[^;&|\r\n]*--expire(?:-unreachable)?(?:=|\s+)now\b|gc\b[^;&|\r\n]*--prune(?:=|\s+)(?:now|all)\b)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejGitRecoveryRegex();

    [GeneratedRegex(LinearCommandStart + @"(?:chmod\s+[^;&|\r\n]*\b777\s['""]?/['""]?(?:\s|$|[;&|])|chown\s+-R\b[^;&|\r\n]*\s['""]?/['""]?(?:\s|$|[;&|]))", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejSystemPermissionsRegex();

    [GeneratedRegex(LinearCommandStart + @"gh\s+(?:(?:repo|release|secret|ssh-key|gpg-key)\s+delete)" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejGhDeleteRegex();

    [GeneratedRegex(LinearCommandStart + @"gh\s+api\b[^;&|\r\n]*(?:-X|--method)(?:=|\s+)DELETE" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejGhApiDeleteRegex();

    [GeneratedRegex(LinearCommandStart + @"gh\s+repo\s+edit\b[^;&|\r\n]*--visibility(?:=|\s+)public" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejGhVisibilityRegex();

    [GeneratedRegex(LinearCommandStart + @"gh\s+auth\s+token" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejGhTokenRegex();

    [GeneratedRegex(LinearCommandStart + @"(?:bw|bws|lpass|keepassxc-cli|rbw|nordpass)" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejPasswordCliRegex();

    // Deliberate difference from upstream DYD-188: the original `pass\s+\S` also matches prose
    // shaped like the password-store CLI (a body line, a table cell, "pass the lease to..."),
    // so a PR body or commit message containing the word "pass" gets denied. This rule blocks
    // three shapes: a known subcommand, a flag, or exactly one name token (`pass <name>` prints
    // the secret) that is bare, quoted (`pass "My Bank"`, spaces allowed inside the quotes) or a
    // `$(...)` substitution. Prose with two or more words after "pass" stays allowed.
    // Named gaps, accepted on purpose: an unquoted all-digit name (`pass 12`), a second word
    // (`pass x y`), an fd of more than one digit (`pass x 10>f`), and the name form written as a
    // markdown table cell: `pass` after a single pipe with its name before a single pipe, as in
    // "| unit | pass OK |", which also lets `true | pass github | xclip` through (the name form
    // ignores stdin). Subcommand and flag forms stay blocked inside a table cell.
    // The subcommand must end on a real word boundary, not `\b`, which also fires between a
    // letter and a hyphen, so "pass show-stopper" would otherwise match "show". After the name,
    // optional spaces lead to one terminator: end, newline, a separator or quote, a redirect with
    // at most one fd digit tied to it (`pass x > f`, `pass x 2>&1`, `pass x &> f`), or a `#`
    // comment. A digit not followed by a redirect is prose ("pass stage 2"). gopass takes the same
    // shapes. The lead-in skips only spaces and tabs, the path prefix stops
    // at `{`, and the quoted and `$(...)` names stop at a newline, quote or paren: each newline
    // or `{` is its own start, so a long run of them cannot rescan the input from every start.
    // These shapes are read on the raw text; RunsPasswordStore then asks that a pass or gopass
    // runs at command position, so a heredoc body, a quoted grep pattern or a PR body saying
    // "pass" is no password-store access (DYD-406).
    [GeneratedRegex(@"(?:^|(?<cell>(?<!\|)\|(?!\|))|\|\||[;&\r\n({`])[ \t]*(?:[^\s;&|'""`(){]*/)?(?:go)?pass(?:\s+(?:show|insert|add|edit|generate|rm|remove|delete|mv|rename|cp|copy|git|init|ls|list|find|search|grep|otp)(?=[ \t]|$|[\r\n;&|<>'""`)])|\s+-\S|\s+(?:(?<q>['""])[^'""\r\n]+\k<q>|\$\([^()\r\n]*\)|(?![0-9]+(?:[\s;&|'""`()<>]|$))[^\s;&|'""`()<>]+)(?=[ \t]*(?:[0-9]?[<>]|$|[\r\n;&|'""`)])|[ \t]+#)(?(cell)(?![ \t]*\|(?!\|))))", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex OndrejPassRegex();

    // A command line that cannot be read for certain keeps the raw shape's verdict, failing closed.
    private static bool RunsPasswordStore(string command)
    {
        if (!OndrejPassRegex().IsMatch(command))
            return false;
        var (found, uncertain) = Runs(command, words => ProgramCall(words) is { Program: "pass" or "gopass" });
        return found || uncertain;
    }

    [GeneratedRegex(LinearCommandStart + @"op\s+(?:read|run|inject|item|document|vault|connect|service-account|events-api|signin)" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejOpRegex();

    [GeneratedRegex(LinearCommandStart + @"security\s+(?:(?:-[a-z]+|--[a-z-]+)\s+)*(?:find-generic-password|find-internet-password|dump-keychain)" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejKeychainRegex();

    [GeneratedRegex(@"--export-secret-(?:key|keys|subkey|subkeys)(?=\s|=|$)", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex OndrejGpgSecretRegex();

    [GeneratedRegex(@"(?:~|\$HOME|\$\{HOME\}|/Users/[^/\s'""]+)/\.password-store(?:/|(?=\s|$|['"";&|]))", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex OndrejPasswordStorePathRegex();

    [GeneratedRegex(LinearCommandStart + @"(?:open\s+-a\s+['""]?(?:1Password|Bitwarden|NordPass|KeePass)|brew\s+(?:uninstall|remove|rm)\b[^;&|\r\n]*\s['""]?(?:1password|bitwarden(?:-cli)?|nordpass|keepassxc|lastpass))(?:\s|$|['""/;&|])|(?:^|[/\s'""])(?:1Password|Bitwarden|NordPass|KeePassXC)\.app(?:\s|$|['""/;&|])", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejPasswordAppRegex();

    // Matches inline interpreter execution: python -c, node -e, ruby -e, perl -e/-E, php -r.
    // Does NOT include bash/sh/zsh -c - those are handled by shell -c subcommand extraction
    // in AnalyzeSubCommand, which analyzes the inner command's file operations instead of
    // blocking outright (blocking all bash -c would cause massive false positives).
    // Does NOT match script file execution (python script.py) or version flags (python --version).
    [GeneratedRegex(@"\b(?:python[23]?|node|ruby|perl)\s+(?:-\w+\s+)*-[ceE]\s|\bphp\s+(?:-\w+\s+)*-r\s", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex InlineInterpreterRegex();
}
