namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>The command-shaped denylist patterns (DYD-188) and what they share.</summary>
public partial class BashCommandAnalyzer
{
    private const string CommandContext = @"^|[\s;&|(){}`!\\]|\s-[a-zA-Z]*c\s*['""]|\bssh\s[^;&|'""]*['""]";
    private const string CommandPath = @"(?:[^\s;&|'""`()]*/)?";

    private const string LinearCommandStart = "(?:" + CommandContext + ")" + CommandPath;

    // QUIRK(.NET): a NonBacktracking regex is built at its first use and folds case by the culture of that moment, and a Turkish one misses RI.
    private const RegexOptions LinearIgnoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

    private const int DangerousPatternTimeoutMs = 250;
    private const string TooComplex = "Command too complex to verify safely";
    internal const int MaxCommandLength = 1_048_576;
    internal const string CommandLengthReason = TooComplex + ": command length exceeds limit of 1048576 characters";

    private const string CommandEndContext = @"\s|$|['""`);&|]";
    private const string LinearCommandEnd = "(?:" + CommandEndContext + ")";

    [GeneratedRegex(LinearCommandStart + @"rm\s+(?:(?:-[a-zA-Z]+|--[a-z-]+)\s+)*(?:['"" ]?/(?:Users(?:/[^/\s'"";&|]+)?/?|\*|)|['"" ]?(?:~|\$HOME|\$\{HOME\})(?:/\*)?/?|[^;&|]*--no-preserve-root)(?:['""\s]|$|[;&|])", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejRmRegex();

    [GeneratedRegex(LinearCommandStart + @"(?:mkfs(?:\.[a-z0-9]+)?" + LinearCommandEnd + @"|diskutil\s+(?:erase\w*|partitionDisk|zeroDisk|secureErase|apfs\s+(?:delete|erase)\w*)" + LinearCommandEnd + @")|>\s*/dev/(?:r?disk\d*|sd[a-z]|nvme\d+)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejDiskRegex();

    [GeneratedRegex(LinearCommandStart + @"sudo(?:\s+-[a-zA-Z-]*(?:=[^\s;&|]*|\s+[^-\s;&|][^\s;&|]*)?)*\s+rm(?:" + CommandEndContext + ")", RegexOptions.NonBacktracking, DangerousPatternTimeoutMs)]
    private static partial Regex OndrejSudoRmRegex();

    [GeneratedRegex(LinearCommandStart + @"(?:curl|wget)\s+[^;&|]*\|\s*(?:sudo\s+)?(?:ba|z|da)?sh" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex OndrejCurlPipeRegex();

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

    [GeneratedRegex(@"(?:^|(?<cell>(?<!\|)\|(?!\|))|\|\||[;&\r\n({`])[ \t]*(?:[^\s;&|'""`(){]*/)?(?:go)?pass(?:\s+(?:show|insert|add|edit|generate|rm|remove|delete|mv|rename|cp|copy|git|init|ls|list|find|search|grep|otp)(?=[ \t]|$|[\r\n;&|<>'""`)])|\s+-\S|\s+(?:(?<q>['""])[^'""\r\n]+\k<q>|\$\([^()\r\n]*\)|(?![0-9]+(?:[\s;&|'""`()<>]|$))[^\s;&|'""`()<>]+)(?=[ \t]*(?:[0-9]?[<>]|$|[\r\n;&|'""`)])|[ \t]+#)(?(cell)(?![ \t]*\|(?!\|))))", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex OndrejPassRegex();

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

    [GeneratedRegex(@"\b(?:python[23]?|node|ruby|perl)\s+(?:-\w+\s+)*-[ceE]\s|\bphp\s+(?:-\w+\s+)*-r\s", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex InlineInterpreterRegex();
}
