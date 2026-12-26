namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>Quoted text that is literal data to the command that reads it, emptied before the bypass checks.</summary>
public partial class BashCommandAnalyzer
{
    // A double-quoted string (backslash escapes skipped, lines spanned) or a single-quoted one, the
    // first that starts.
    [GeneratedRegex(@"""(?:[^""\\]|\\.)*""|(?<single>'[^']*')", RegexOptions.NonBacktracking)]
    private static partial Regex QuotedTextRegex();

    // A piece's layout: each double-quoted string emptied, so a line break left in the piece separates
    // commands. One spanning lines, a bare carriage return among the breaks (DYD-641), is emptied only
    // where each reading of the piece holds it in a word: an apostrophe in a comment quotes nothing, so
    // it hides no line break after it. Single-quoted text is kept, so a line break in it counts
    // (DYD-421); literal data is emptied before (DYD-422).
    private static string Layout(string code)
    {
        if (code.AsSpan().IndexOfAny('"', '\'') < 0)
            return code;
        var words = new Lazy<List<WordSubstrings>?>(() =>
        {
            var read = CommandLines(code, ShellDialect.Unknown);
            return read.Uncertain ? null : read.Lines.Where(line => line.Text == code)
                .Select(line => new WordSubstrings(line.Commands.SelectMany(command => command.Words))).ToList();
        });
        return QuotedTextRegex().Replace(code, quoted =>
            quoted.Groups["single"].Success || (quoted.Value.AsSpan().IndexOfAny('\n', '\r') >= 0 && !IsQuotedWord(quoted, words.Value))
                ? quoted.Value
                : "\"\"");
    }

    // bash's escapes inside double quotes: \$, \`, \" and \\.
    [GeneratedRegex(@"\\([$`""\\])")]
    private static partial Regex DoubleQuotedEscapeRegex();

    private static bool IsQuotedWord(Match quoted, List<WordSubstrings>? words)
    {
        var raw = quoted.Value[1..^1];
        var unescaped = DoubleQuotedEscapeRegex().Replace(raw, "$1");
        return words != null && words.All(index => index.Contains(raw) || index.Contains(unescaped));
    }

    // A suffix automaton indexes all word substrings in linear space and time. -1 separates words
    // outside the UTF-16 alphabet, so a query cannot accidentally span two words. Layout used to
    // search every word again for every multiline quote, quadratic even on ordinary echo commands.
    private sealed class WordSubstrings
    {
        private sealed class State(int length)
        {
            public int Length { get; } = length;
            public int Link { get; set; } = -1;
            public Dictionary<int, int> Next { get; init; } = [];
        }

        private readonly List<State> _states = [new(0)];
        private int _last;

        public WordSubstrings(IEnumerable<string> words)
        {
            // A group word already contains its children's words. Index longer words first so
            // nested readings do not store the same text once per enclosing group again.
            foreach (var word in words.Distinct(StringComparer.Ordinal).OrderByDescending(word => word.Length))
            {
                if (Contains(word))
                    continue;
                foreach (var character in word)
                    Append(character);
                Append(-1);
            }
        }

        public bool Contains(string text)
        {
            var state = 0;
            foreach (var character in text)
                if (!_states[state].Next.TryGetValue(character, out state))
                    return false;
            return true;
        }

        private void Append(int character)
        {
            var current = _states.Count;
            _states.Add(new State(_states[_last].Length + 1));
            var previous = _last;
            while (previous >= 0 && _states[previous].Next.TryAdd(character, current))
                previous = _states[previous].Link;
            _states[current].Link = previous < 0 ? 0 : Link(previous, character);
            _last = current;
        }

        private int Link(int previous, int character)
        {
            var next = _states[previous].Next[character];
            if (_states[previous].Length + 1 == _states[next].Length)
                return next;
            var clone = _states.Count;
            _states.Add(new State(_states[previous].Length + 1)
            {
                Link = _states[next].Link,
                Next = new Dictionary<int, int>(_states[next].Next),
            });
            while (previous >= 0 && _states[previous].Next.GetValueOrDefault(character, -1) == next)
            {
                _states[previous].Next[character] = clone;
                previous = _states[previous].Link;
            }
            _states[next].Link = clone;
            return clone;
        }
    }

    // sed: only read and in-place-substitute flags. -i and --in-place must be bare, with no backup
    // suffix, which renames the file elsewhere.
    private const string SedShortFlags = "nErszu";
    private static readonly HashSet<string> SedLongOptions = new(StringComparer.Ordinal)
        { "posix", "regexp-extended", "separate", "null-data", "unbuffered", "quiet", "silent", "sandbox" };

    // A printf %n conversion, which assigns the variable its argument names.
    [GeneratedRegex(@"%[^A-Za-z%]*n")]
    private static partial Regex PrintfAssignmentRegex();

    // A lone & outside quotes: bash's background job, or PowerShell's call operator.
    [GeneratedRegex(@"(?<![&>])&(?![&>])")]
    private static partial Regex LoneAmpersandRegex();

    // Typographic quotes, which open and close PowerShell strings as ' and " do.
    private const string TypographicQuotes = "\u2018\u2019\u201A\u201B\u201C\u201D\u201E";

    // One sed s command: a punctuation delimiter, two parts it ends (a backslash escapes the next
    // character), then only the g, p, i, I, m, M or count flags; e would run the result, w write a file.
    [GeneratedRegex(@"^s(?<d>[^\w\s\\])(?:(?!\k<d>)(?:\\.|[^\\]))*\k<d>(?:(?!\k<d>)(?:\\.|[^\\]))*\k<d>[gpiImM0-9]*\z", RegexOptions.Singleline)]
    private static partial Regex SedSubstitutionRegex();

    // bash's echo reads leading -n, -e and -E clusters as flags and stops at the first other word.
    [GeneratedRegex(@"^-[neE]+$")]
    private static partial Regex EchoFlagsRegex();

    // A single-quoted argument one reading certifies as literal data: its quotes and the word holding
    // them, where that reading places them.
    private readonly record struct DataQuote(Range Quote, Range Word);

    /// <summary>
    /// The code with each single-quoted argument that is literal data emptied to '' (DYD-422): bash's
    /// reading and PowerShell's both certify it in the same word (<see cref="DataQuotes"/>), whatever
    /// shell the call declares, since a declared shell can still hand the text to the other (a Codex
    /// pwsh envelope from a bash caller). Text only PowerShell pairs into one string, such as
    /// don\'t ... won\'t, stays searched as on master. Anything else is kept and searched, failing closed.
    /// </summary>
    private static string WithoutLiteralData(string code)
    {
        var data = DataQuotes(code, posix: true);
        data.IntersectWith(DataQuotes(code, posix: false));
        return Emptied(code, data.Select(quote => quote.Quote));
    }

    // The text with each quote replaced by '', in one pass: the quotes one reading holds never overlap.
    private static string Emptied(string text, IEnumerable<Range> quotes)
    {
        var emptied = new StringBuilder(text.Length);
        var at = 0;
        foreach (var quote in quotes.OrderBy(quote => quote.Start.Value))
        {
            emptied.Append(text, at, quote.Start.Value - at).Append("''");
            at = quote.End.Value;
        }
        return emptied.Append(text, at, text.Length - at).ToString();
    }

    /// <summary>
    /// The single-quoted arguments one reading of a line holds as literal data: the whole line reads,
    /// for certain, as one data command (<see cref="IsOneDataCommand"/>) and has no text a shell may
    /// read otherwise (<see cref="MayReadOtherwise"/>). A substitution outside single quotes is never
    /// emptied, so it is still found.
    /// </summary>
    private static HashSet<DataQuote> DataQuotes(string code, bool posix)
    {
        // Text with no single quote of either reading holds none to empty, so it is not read (DYD-723).
        if (code.AsSpan().IndexOfAny("'\u2018\u2019\u201A\u201B") < 0)
            return [];

        var reading = ShellReader.Read(code, posix);
        var quotes = reading.Source.SingleQuotes;
        return reading.Commands is [var command] && IsOneDataCommand(reading, command)
            && !MayReadOtherwise(code, Emptied(code, quotes))
            ? [.. DataQuotesIn(command, quotes)]
            : [];
    }

    /// <summary>
    /// Whether the reading is certain and its one command, with no substitution, PowerShell group
    /// word, group, continuation, pipe, background, heredoc or here-string, is sed that only
    /// substitutes (<see cref="SedScriptIndex"/>), printf with no option and no %n conversion (-v
    /// assigns a variable, and bash evaluates its subscript), or echo with only bash's leading -n,
    /// -e and -E flags, or with no parameter word in PowerShell, where -OutVariable and the other
    /// common parameters assign variables. Named exactly, with no path, case change or assignment word.
    /// </summary>
    private static bool IsOneDataCommand(ShellReader.Reading reading, ShellReader.Command command) =>
        !reading.Failed && reading.Source.Executions.Count == 0 && !command.UncertainFeed && !command.PipesOutput
        && command.Stdin.Count == 0 && command.Bodies.Count == 0 && command.Words switch
        {
            ["sed", ..] => SedScriptIndex(command.Words) > 0,
            ["printf", .. var rest] => rest is not [['-', ..], ..] && !rest.Any(PrintfAssignmentRegex().IsMatch),
            ["echo", .. var rest] => reading.Source.Posix ? rest.TakeWhile(IsOption).All(EchoFlagsRegex().IsMatch) : !rest.Any(IsPowerShellParameter),
            _ => false,
        };

    private static bool IsOption(string word) => word is ['-', _, ..];

    // A PowerShell parameter word starts with a hyphen, an en dash, an em dash or a horizontal bar.
    private static bool IsPowerShellParameter(string word) => word is ['-' or '\u2013' or '\u2014' or '\u2015', ..];

    // Text outside single quotes a shell may read otherwise, in either reading: bash's $'...', a lone
    // &, a caret (an escape only to cmd), PowerShell's stop-parsing token --%, a typographic quote
    // anywhere, a character that expands a word into others (a glob * ? [, a brace {, a tilde ~,
    // PowerShell's @ splat), so an option, operand or target the guard reads may not be the one that
    // runs, or a break character (<see cref="IsBreakCharacter"/>).
    private static bool MayReadOtherwise(string code, string outside) =>
        outside.Contains("$'", StringComparison.Ordinal) || LoneAmpersandRegex().IsMatch(outside)
        || outside.AsSpan().IndexOfAny("^*?[{~@") >= 0 || outside.Contains("--%", StringComparison.Ordinal)
        || code.AsSpan().IndexOfAny(TypographicQuotes) >= 0 || outside.Any(IsBreakCharacter);

    // A character a shell may read as a line or statement break, or the readers may not model: a
    // carriage return (pwsh ends a statement at a bare one, where the readers see a space), any
    // other control character but tab and line feed (C0, DEL, C1 and NEL among them), and every
    // Unicode line or paragraph separator. Inside single quotes both shells keep them literal.
    private static bool IsBreakCharacter(char c) => c is not ('\t' or '\n')
        && (char.IsControl(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.LineSeparator
            or System.Globalization.UnicodeCategory.ParagraphSeparator);

    // The quotes in words the command takes as data, each with its word: any word of printf or echo,
    // and only the script of sed, whose other words are files it rewrites. Quotes and words come in
    // reading order, so one walk pairs them (DYD-723); a quote out of order is left unpaired and kept.
    private static IEnumerable<DataQuote> DataQuotesIn(ShellReader.Command command, IEnumerable<Range> quotes)
    {
        var script = command.Words[0] == "sed" ? SedScriptIndex(command.Words) : -1;
        var word = 0;
        foreach (var quote in quotes)
        {
            while (word < command.WordRanges.Count && command.WordRanges[word].End.Value < quote.End.Value)
                word++;
            if (word < command.WordRanges.Count && command.WordRanges[word].Start.Value <= quote.Start.Value
                && (script < 0 || script == word))
                yield return new DataQuote(quote, command.WordRanges[word]);
        }
    }

    /// <summary>
    /// The index of a sed's one script when the sed only substitutes, or -1: every option, before
    /// and after the script, is on sed's closed list (<see cref="IsSedOption"/>), so none names a
    /// script, a script file or a backup suffix, and the first word after the options is one s
    /// command (<see cref="SedSubstitutionRegex"/>), so no e, w, r, R or W command or flag runs or
    /// writes a file.
    /// </summary>
    private static int SedScriptIndex(List<string> words)
    {
        var script = words.FindIndex(1, word => !IsOption(word) || word == "--");
        if (script > 0 && words[script] == "--")
            script++;
        return script > 0 && script < words.Count
            && words.Skip(1).Where(word => IsOption(word) && word != "--").All(IsSedOption)
            && SedSubstitutionRegex().IsMatch(words[script])
            ? script
            : -1;
    }

    // A cluster of the listed flags, which may end in a bare i, or an exact listed long option or a
    // bare --in-place. sed reads anything after an i as its backup suffix, so -i.bak, -is and -ifoo
    // are not; nor are --in-place=, -e, -f, -l, an abbreviation or any other option.
    private static bool IsSedOption(string option) => option.StartsWith("--", StringComparison.Ordinal)
        ? option == "--in-place" || SedLongOptions.Contains(option[2..])
        : SedFlags(option).All(SedShortFlags.Contains);

    // A short cluster's letters before a trailing bare i.
    private static string SedFlags(string option) => option.EndsWith('i') ? option[1..^1] : option[1..];
}
