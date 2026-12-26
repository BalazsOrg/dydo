namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>Where a command's heredocs and here-strings open and close.</summary>
public partial class BashCommandAnalyzer
{
    // Heredoc detection - strip $(cat <<'WORD'...WORD) to prevent false positives
    [GeneratedRegex(@"\$\(cat\s+<<-?'?""?(\w+)""?'?\s*\n[\s\S]*?\n\1\s*\)")]
    private static partial Regex CatHeredocRegex();

    [GeneratedRegex(@"\$\(cat\s+<<-?'?""?(\w+)""?'?[^\S\n]*\n")]
    private static partial Regex CatHeredocOpenerRegex();

    [GeneratedRegex(@"\n(\w+)\s*\)")]
    private static partial Regex CatHeredocCloserRegex();

    // An unmatched opener must not search the remaining text again. A matching delimiter after
    // the opener's first newline guarantees the original regex succeeds at that opener; keeping
    // that regex preserves its greedy header, lazy body and exact replacement extent.
    private static string StripCatHeredocs(string text)
    {
        Dictionary<string, int> closing = new(StringComparer.Ordinal);
        foreach (Match closer in CatHeredocCloserRegex().Matches(text))
            closing[closer.Groups[1].Value] = closer.Index;
        if (closing.Count == 0)
            return text;

        var result = new StringBuilder(text.Length);
        var start = 0;
        for (var opener = CatHeredocOpenerRegex().Match(text); opener.Success;
            opener = CatHeredocOpenerRegex().Match(text, Math.Max(start, opener.Index + opener.Length)))
        {
            if (closing.GetValueOrDefault(opener.Groups[1].Value, -1) < opener.Index + opener.Length)
                continue;
            var match = CatHeredocRegex().Match(text, opener.Index);
            result.Append(text, start, match.Index - start).Append("HEREDOC_STRIPPED");
            start = match.Index + match.Length;
        }
        return result.Append(text, start, text.Length - start).ToString();
    }

    // Any heredoc (<<WORD, <<'WORD', <<"WORD", <<-WORD; a word of letters, digits, _ and -, such as
    // END-OF-FILE, ending where the shell's word ends): group 1 is the opener line, then the body and
    // the delimiter line with its line break. Group 3 is the delimiter's quote: a quoted delimiter
    // makes the body literal. With <<- the delimiter may be tab-indented. A delimiter line with
    // trailing blanks, which the shell does not take, ends the match early, never late.
    [GeneratedRegex(@"(?<!<)(<<(-)?[ \t]*(['""]?)([\w-]+)\3(?=[\s;&|<>()])[^\n]*\n)[\s\S]*?^(?(2)\t*)\4[ \t]*\r?$\n?", RegexOptions.Multiline)]
    private static partial Regex HeredocBodyRegex();

    // A PowerShell here-string: @' or @" ends its line, '@ or "@ starts the closing line. @' is literal.
    [GeneratedRegex(@"@(['""])[ \t]*\r?\n[\s\S]*?^\1@", RegexOptions.Multiline)]
    private static partial Regex HereStringRegex();

    // Where HeredocBodyRegex and HereStringRegex can start, up to the body: group 1 the dash, 2 the
    // quote and 3 the delimiter of a heredoc; group 1 the quote of a here-string.
    [GeneratedRegex(@"(?<!<)<<(-)?[ \t]*(['""]?)([\w-]+)\2(?=[\s;&|<>()])")]
    private static partial Regex HeredocOpenerRegex();

    [GeneratedRegex(@"@(['""])[ \t]*\r?\n")]
    private static partial Regex HereStringOpenerRegex();

    // The delimiter HeredocBodyRegex reads after << when it takes a dash after it as the delimiter's own.
    [GeneratedRegex(@"\G[\w-]+(?=[\s;&|<>()])")]
    private static partial Regex DashDelimiterRegex();

    // The positions, in order, where HeredocBodyRegex and HereStringRegex match: each opener a later
    // line closes; and each heredoc the command's own reading read, from its << to after its last line.
    private sealed record ClosedBodyOpeners(List<int> Heredocs, List<int> HereStrings, HashSet<(int Opener, int End)> ReadHeredocs);

    /// <summary>
    /// Where a heredoc or here-string of the text can match: each opener a line after it closes.
    /// Searching from an opener that nothing closes reads to the end of the text, once per such
    /// opener, quadratic in quoted text full of them (DYD-723); the body regexes run only from these.
    /// </summary>
    private static ClosedBodyOpeners ClosedOpeners(string text, ShellReader.Reading reading)
    {
        var closing = ClosingLines(text);
        List<int> heredocs = [];
        var lineEnd = -1;
        for (var opener = HeredocOpenerRegex().Match(text); opener.Success; opener = opener.NextMatch())
        {
            var body = NextAt(text, '\n', opener.Index + opener.Length, ref lineEnd) + 1;
            var dash = opener.Groups[1].Success;
            if ((dash ? closing.Tabbed : closing.Untabbed).GetValueOrDefault(opener.Groups[3].Value, -1) >= body
                || (dash && DashDelimiterRegex().Match(text, opener.Index + 2) is { Success: true } own
                    && closing.Untabbed.GetValueOrDefault(own.Value, -1) >= body))
                heredocs.Add(opener.Index);
        }

        List<int> hereStrings = [];
        for (var opener = HereStringOpenerRegex().Match(text); opener.Success; opener = opener.NextMatch())
        {
            if ((opener.Groups[1].Value == "'" ? closing.Single : closing.Double) >= opener.Index + opener.Length)
                hereStrings.Add(opener.Index);
        }
        return new ClosedBodyOpeners(heredocs, hereStrings, [.. reading.Commands.SelectMany(command => command.Bodies)
            .Where(body => body.Kind == ShellReader.BodyKind.Heredoc).Select(body => (body.Whole.Start.Value, body.Whole.End.Value))]);
    }

    // Where each line of the text could close a body, the last line that does: a heredoc's delimiter
    // is the line less one trailing CR and its trailing blanks, less its leading tabs too after <<-;
    // a here-string closes at a line that starts with its quote and @.
    private static (Dictionary<string, int> Untabbed, Dictionary<string, int> Tabbed, int Single, int Double) ClosingLines(string text)
    {
        Dictionary<string, int> untabbed = new(StringComparer.Ordinal);
        Dictionary<string, int> tabbed = new(StringComparer.Ordinal);
        var (single, @double) = (-1, -1);
        for (var at = 0; at <= text.Length;)
        {
            var end = text.IndexOf('\n', at) is var newline and >= 0 ? newline : text.Length;
            var line = text.AsSpan(at, end - at);
            single = line.StartsWith("'@", StringComparison.Ordinal) ? at : single;
            @double = line.StartsWith("\"@", StringComparison.Ordinal) ? at : @double;
            line = (line is [.., '\r'] ? line[..^1] : line).TrimEnd(" \t");
            untabbed[line.ToString()] = at;
            tabbed[line.TrimStart('\t').ToString()] = at;
            at = end + 1;
        }
        return (untabbed, tabbed, single, @double);
    }

    // Choose the first body before matching it. Eagerly matching both kinds rereads a long later
    // body for every earlier body of the other kind, even though that later match is discarded.
    private static int FirstOpener(List<int> openers, int start)
    {
        var at = openers.BinarySearch(start);
        at = at < 0 ? ~at : at;
        return at < openers.Count ? openers[at] : int.MaxValue;
    }
}
