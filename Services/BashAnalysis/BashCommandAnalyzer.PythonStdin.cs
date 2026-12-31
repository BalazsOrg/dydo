namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>Whether a command runs a Python program from its standard input.</summary>
public partial class BashCommandAnalyzer
{
    [GeneratedRegex(@"\bpy(?:thon[0-9.]*)?w?(?:\.exe)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex PythonWordRegex();

    [GeneratedRegex(@"\bpy(?:thon[0-9.]*)?w?(?:\.exe)?(?:\s+-\S+)*\s+-(?=\s|$|[;&|)])", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex PythonDashRegex();

    [GeneratedRegex(@"^py(?:thon[0-9.]*)?w?$")]
    private static partial Regex PythonProgramRegex();

    private static readonly HashSet<string> PythonInfoFlags = new(StringComparer.Ordinal)
        { "-V", "-VV", "--version", "-h", "-?", "--help", "--help-env", "--help-xoptions", "--help-all", "--list", "--list-paths", "-0", "-0p" };

    private enum PythonSource { None, NoOperand, Dash }

    private static bool RunsPythonFromStdin(string command)
    {
        if (!PythonWordRegex().IsMatch(command))
            return false;
        var (dash, uncertain) = Runs(command, words => PythonSourceOf(words) == PythonSource.Dash);
        return dash || (uncertain && PythonDashRegex().IsMatch(command))
            || CommandLines(MarkFeeds(command), ShellDialect.Unknown).Lines.SelectMany(line => line.Commands)
                .Any(read => read.Fed && PythonSourceOf(read.Words) == PythonSource.NoOperand);
    }

    private const string PipeMark = "\u0002";
    private const string RedirectMark = "\u0003";

    [GeneratedRegex(@"(?<![|>\\])\|&?(?!\|)[ \t({]*")]
    private static partial Regex PipeRegex();

    [GeneratedRegex(@"(?:(?<=^|[\s;&|(){}])\d+|(?<![<\d\\]))<(?!#)")]
    private static partial Regex InputRedirectionRegex();

    private static string MarkFeeds(string command) =>
        InputRedirectionRegex().Replace(PipeRegex().Replace(command, pipe => pipe.Value + PipeMark + " "), redirect => $" {RedirectMark} {redirect.Value}");

    private static PythonSource PythonSourceOf(IReadOnlyList<string> words)
    {
        var at = CommandPosition.Skip(words);
        if (at >= words.Count || LooksUp(words, at))
            return PythonSource.None;

        IEnumerable<int> programs = IsPythonProgram(words[at]) ? [at] : RunPythonPrograms(words, at);
        var source = programs.Select(program => PythonArgumentsSource(words, program)).DefaultIfEmpty().Max();
        return source == PythonSource.NoOperand && words.Take(at).Any(word => CommandPosition.ProgramName(word) == "xargs")
            ? PythonSource.None
            : source;
    }

    private static bool IsPythonProgram(string word) => PythonProgramRegex().IsMatch(CommandPosition.ProgramName(word));

    private static PythonSource PythonArgumentsSource(IReadOnlyList<string> words, int program)
    {
        for (var i = program + 1; i < words.Count; i++)
        {
            var word = words[i];
            if (word == "-")
                return PythonSource.Dash;
            if (word.Length < 2 || word[0] != '-' || PythonInfoFlags.Contains(word)
                || (word[1] != '-' && word.AsSpan(1).IndexOfAny('c', 'm') >= 0))
                return PythonSource.None;
            if (word is "-W" or "-X" or "--check-hash-based-pycs")
                i++;
        }

        return PythonSource.NoOperand;
    }

    private static IEnumerable<int> RunPythonPrograms(IReadOnlyList<string> words, int program)
    {
        var through = program;
        foreach (var run in LeadingOperands(words, program + 1).Where(i => words[i] == "run"))
        {
            if (run < through)
                continue;
            foreach (var operand in LeadingOperands(words, run + 1))
            {
                through = operand;
                if (IsPythonProgram(words[operand]))
                    yield return operand;
            }
        }
    }

    private static IEnumerable<int> LeadingOperands(IReadOnlyList<string> words, int from)
    {
        var afterOption = false;
        for (var i = from; i < words.Count; i++)
        {
            var option = words[i].Length > 1 && words[i][0] == '-';
            if (!option)
            {
                yield return i;
                if (!afterOption)
                    yield break;
            }

            afterOption = option && !words[i].Contains('=');
        }
    }

    private static bool LooksUp(IReadOnlyList<string> words, int program) =>
        words.Take(program).SkipWhile(word => CommandPosition.ProgramName(word) != "command").Skip(1)
            .TakeWhile(word => word.StartsWith('-')).Any(word => word.AsSpan(1).IndexOfAny('v', 'V') >= 0);

    private const int MaxCommandLineDepth = 8;

    private sealed record CommandLine(string Text, List<ReadCommand> Commands, bool TooDeep);
}
