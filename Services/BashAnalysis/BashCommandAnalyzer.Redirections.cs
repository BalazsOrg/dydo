namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>The files a command's redirections read and write.</summary>
public partial class BashCommandAnalyzer
{
    // Every output redirection, with or without an fd number (DYD-640): > >> >| &> &>> N> N>> N>| and
    // >&word. The fd is a whole word of digits; a word ending in digits runs into the operator
    // (word2>file), which bash reads as the word and a plain >file, a write to the target either way.
    // The atomic digit run is tried only where a word starts, so a long run is scanned once.
    [GeneratedRegex(@"(?<fd>(?<![^\s;&|()`])(?>[0-9]+)|&)?(?<op>>>?[|&]?)\s*(?<target>[^\s|;&><]+)")]
    private static partial Regex OutputRedirectRegex();

    // The target after a backslash-newline continuation (or several) that follows the operator.
    [GeneratedRegex(@"\G(?:\r?\n[ \t]*\\)*\r?\n[ \t]*(?<target>[^\s|;&><]+)")]
    private static partial Regex ContinuedTargetRegex();

    [GeneratedRegex(@"^/dev/(?:null|stdout|stderr|tty|fd/[0-9]+)$")]
    private static partial Regex OutputSinkRegex();

    [GeneratedRegex(@"<\s*([^\s|;&><]+)")]
    private static partial Regex InputRedirectRegex();

    // fd duplication or close (>&2, 2>&1, 3>&1-, 2>&-) names a descriptor, not a file; >&$fd is a write,
    // since bash writes a file when the expanded word is no number. A redirection read only since DYD-640
    // (a digit before the operator, >| or >&) into a sink writes no file either: as a write it would
    // refuse a stderr silencer beside a $ word. A plain Bash > to literal /dev/null discards stdout too.
    private static bool WritesNoFile(bool newlyRead, string op, string target, bool powerShell)
    {
        var word = ShellEndedWord(target, powerShell);
        return (!powerShell && op == ">" && target == "/dev/null")
            || (op[^1] == '&' && word.Length > 0 && word.TrimEnd('-').All(char.IsAsciiDigit))
            || (newlyRead && (OutputSinkRegex().IsMatch(word)
                || (powerShell && target.StartsWith("$null", StringComparison.OrdinalIgnoreCase)
                    && word.Equals("$null", StringComparison.OrdinalIgnoreCase))));
    }

    // The word a redirection target names where the shell ends it, read once left to right: quotes
    // removed, and ended at the first unquoted ) or ` that closes the substitution or subshell around
    // the redirection, text after it included. In PowerShell } closes a script block and ends it too;
    // bash ends no word at }, so 2>/dev/null} writes the file /dev/null}.
    private static string ShellEndedWord(string target, bool powerShell)
    {
        var ends = powerShell ? ")`}" : ")`";
        var word = new StringBuilder(target.Length);
        char? quote = null;
        for (var i = 0; i < target.Length; i++)
        {
            var c = target[i];
            if (PreserveTargetEscape(target, ref i, quote, powerShell, word))
                continue;
            if (quote is null && ends.Contains(c))
                break;
            if (c == quote)
                quote = null;
            else if (quote is null && c is '"' or '\'')
                quote = c;
            else
                word.Append(c);
        }
        return word.ToString();
    }

    // Escape pairs cannot become quote boundaries or closing delimiters. Keep their spelling so
    // classification grants no new sink exemption by decoding an escaped filename. PowerShell also
    // doubles a quoted delimiter; the resulting literal quote is part of the filename.
    private static bool PreserveTargetEscape(string target, ref int i, char? quote, bool powerShell, StringBuilder word)
    {
        if (i + 1 == target.Length)
            return false;
        var c = target[i];
        if (powerShell && c == quote && target[i + 1] == c)
        {
            word.Append(c);
            i++;
            return true;
        }
        if (quote == '\'' || (c != '\\' && !(powerShell && quote == '"' && c == '`')))
            return false;
        word.Append(c).Append(target[++i]);
        return true;
    }

    private static void AnalyzeRedirection(string command, BashAnalysisResult result, bool powerShell)
    {
        var outputRedirects = OutputRedirectRegex().Matches(command);
        foreach (Match match in outputRedirects)
        {
            var (fd, op, target) = (match.Groups["fd"].Value, match.Groups["op"], match.Groups["target"].Value);
            var newlyRead = op.Value[^1] is '|' or '&' || (op.Index > 0 && char.IsAsciiDigit(command[op.Index - 1]));
            if (newlyRead && target == "\\" && ContinuedTargetRegex().Match(command, match.Index + match.Length) is { Success: true } continued)
                target = continued.Groups["target"].Value;
            var path = target.Trim('"', '\'');
            if (LooksLikePath(path) && !WritesNoFile(newlyRead, op.Value, target, powerShell))
            {
                result.Operations.Add(new FileOperation
                {
                    Type = FileOperationType.Write,
                    Path = path,
                    Command = fd + op.Value
                });
            }
        }

        var inputRedirects = InputRedirectRegex().Matches(command);
        foreach (Match match in inputRedirects)
        {
            var path = match.Groups[1].Value.Trim('"', '\'');
            if (!string.IsNullOrEmpty(path) && !path.StartsWith("<") && LooksLikePath(path))
            {
                result.Operations.Add(new FileOperation
                {
                    Type = FileOperationType.Read,
                    Path = path,
                    Command = "<"
                });
            }
        }
    }
}
