namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>Quoted text that is literal data to the command that reads it, emptied before the bypass checks.</summary>
public partial class BashCommandAnalyzer
{
    [GeneratedRegex(@"""(?:[^""\\]|\\.)*""|(?<single>'[^']*')", RegexOptions.NonBacktracking)]
    private static partial Regex QuotedTextRegex();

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

    [GeneratedRegex(@"\\([$`""\\])")]
    private static partial Regex DoubleQuotedEscapeRegex();

    private static bool IsQuotedWord(Match quoted, List<WordSubstrings>? words)
    {
        var raw = quoted.Value[1..^1];
        var unescaped = DoubleQuotedEscapeRegex().Replace(raw, "$1");
        return words != null && words.All(index => index.Contains(raw) || index.Contains(unescaped));
    }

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

    private const string SedShortFlags = "nErszu";
    private static readonly HashSet<string> SedLongOptions = new(StringComparer.Ordinal)
        { "posix", "regexp-extended", "separate", "null-data", "unbuffered", "quiet", "silent", "sandbox" };

    [GeneratedRegex(@"%[^A-Za-z%]*n")]
    private static partial Regex PrintfAssignmentRegex();

    [GeneratedRegex(@"(?<![&>])&(?![&>])")]
    private static partial Regex LoneAmpersandRegex();

    private const string TypographicQuotes = "\u2018\u2019\u201A\u201B\u201C\u201D\u201E";

    [GeneratedRegex(@"^s(?<d>[^\w\s\\])(?:(?!\k<d>)(?:\\.|[^\\]))*\k<d>(?:(?!\k<d>)(?:\\.|[^\\]))*\k<d>[gpiImM0-9]*\z", RegexOptions.Singleline)]
    private static partial Regex SedSubstitutionRegex();

    [GeneratedRegex(@"^-[neE]+$")]
    private static partial Regex EchoFlagsRegex();

    private readonly record struct DataQuote(Range Quote, Range Word);

    private static string WithoutLiteralData(string code)
    {
        var data = DataQuotes(code, posix: true);
        data.IntersectWith(DataQuotes(code, posix: false));
        return Emptied(code, data.Select(quote => quote.Quote));
    }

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

    private static HashSet<DataQuote> DataQuotes(string code, bool posix)
    {
        if (code.AsSpan().IndexOfAny("'\u2018\u2019\u201A\u201B") < 0)
            return [];

        var reading = ShellReader.Read(code, posix);
        var quotes = reading.Source.SingleQuotes;
        return reading.Commands is [var command] && IsOneDataCommand(reading, command)
            && !MayReadOtherwise(code, Emptied(code, quotes))
            ? [.. DataQuotesIn(command, quotes)]
            : [];
    }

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

    private static bool IsPowerShellParameter(string word) => word is ['-' or '\u2013' or '\u2014' or '\u2015', ..];

    private static bool MayReadOtherwise(string code, string outside) =>
        outside.Contains("$'", StringComparison.Ordinal) || LoneAmpersandRegex().IsMatch(outside)
        || outside.AsSpan().IndexOfAny("^*?[{~@") >= 0 || outside.Contains("--%", StringComparison.Ordinal)
        || code.AsSpan().IndexOfAny(TypographicQuotes) >= 0 || outside.Any(IsBreakCharacter);

    private static bool IsBreakCharacter(char c) => c is not ('\t' or '\n')
        && (char.IsControl(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.LineSeparator
            or System.Globalization.UnicodeCategory.ParagraphSeparator);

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

    private static bool IsSedOption(string option) => option.StartsWith("--", StringComparison.Ordinal)
        ? option == "--in-place" || SedLongOptions.Contains(option[2..])
        : SedFlags(option).All(SedShortFlags.Contains);

    private static string SedFlags(string option) => option.EndsWith('i') ? option[1..^1] : option[1..];
}
