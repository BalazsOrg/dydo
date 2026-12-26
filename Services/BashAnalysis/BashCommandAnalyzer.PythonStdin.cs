namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>Whether a command runs a Python program from its standard input.</summary>
public partial class BashCommandAnalyzer
{
    [GeneratedRegex(@"\bpy(?:thon[0-9.]*)?w?(?:\.exe)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex PythonWordRegex();

    // python -, the form a command line that cannot be read for certain is still refused for.
    [GeneratedRegex(@"\bpy(?:thon[0-9.]*)?w?(?:\.exe)?(?:\s+-\S+)*\s+-(?=\s|$|[;&|)])", RegexOptions.IgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex PythonDashRegex();

    [GeneratedRegex(@"^py(?:thon[0-9.]*)?w?$")]
    private static partial Regex PythonProgramRegex();

    private static readonly HashSet<string> PythonInfoFlags = new(StringComparer.Ordinal)
        { "-V", "-VV", "--version", "-h", "-?", "--help", "--help-env", "--help-xoptions", "--help-all", "--list", "--list-paths", "-0", "-0p" };

    // Where a Python call takes its program from, when not from a script, -c or -m; a later one reads stdin more surely.
    private enum PythonSource { None, NoOperand, Dash }

    /// <summary>
    /// A Python program is read from stdin when a Python call names - as its program, or names none
    /// while something feeds its stdin: a pipe, a &lt; redirection, a heredoc or a here-string.
    /// </summary>
    private static bool RunsPythonFromStdin(string command)
    {
        if (!PythonWordRegex().IsMatch(command))
            return false;
        var (dash, uncertain) = Runs(command, words => PythonSourceOf(words) == PythonSource.Dash);
        return dash || (uncertain && PythonDashRegex().IsMatch(command))
            || CommandLines(MarkFeeds(command), ShellDialect.Unknown).Lines.SelectMany(line => line.Commands)
                .Any(read => read.Fed && PythonSourceOf(read.Words) == PythonSource.NoOperand);
    }

    // Written as words of their own after a pipe and before a < redirection; no command line holds them.
    private const string PipeMark = "\u0002";
    private const string RedirectMark = "\u0003";

    // A pipe (| or |&, not ||, >| or \|), with the spaces and the ( or { of a group it leads into.
    [GeneratedRegex(@"(?<![|>\\])\|&?(?!\|)[ \t({]*")]
    private static partial Regex PipeRegex();

    // A < redirection, with any fd digits that start its word; << and <<< are one, \< is no
    // redirection and <# opens a PowerShell comment.
    [GeneratedRegex(@"(?:(?<=^|[\s;&|(){}])\d+|(?<![<\d\\]))<(?!#)")]
    private static partial Regex InputRedirectionRegex();

    /// <summary>
    /// The command line with a mark word after each pipe and before each &lt; redirection, so the
    /// reading (<see cref="CommandLines"/>) finds a mark only where the shell pipes or redirects: as the
    /// first word of the command a pipe leads into, the first in a group or a substitution included,
    /// or as a word of the command a &lt; feeds. In quotes, a comment or a body a command reads, a mark
    /// is text of that word or body, and in a command string it is read with that string.
    /// </summary>
    private static string MarkFeeds(string command) =>
        InputRedirectionRegex().Replace(PipeRegex().Replace(command, pipe => pipe.Value + PipeMark + " "), redirect => $" {RedirectMark} {redirect.Value}");

    /// <summary>
    /// Where a Python call (python, python3.12, pythonw or py, under any path, case or .exe) takes its
    /// program: <c>Dash</c> when its first operand is -, <c>NoOperand</c> when it has none, so it reads
    /// stdin when something feeds it and prompts otherwise. The call is the command's program, or the
    /// program a run subcommand starts (<see cref="RunPythonPrograms"/>). A script operand, -c or -m (a
    /// short option cluster naming c or m), a help or version flag, operands xargs supplies, a lookup
    /// by command -v or -V, and any other command are <c>None</c>.
    /// </summary>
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

    // Where the Python call at words[program] takes its program from, by the words after it.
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

    /// <summary>
    /// The Python words a run subcommand may start, by one shape whatever the runner (uv run, poetry
    /// run, conda run -n env, ...): the program's first operand is the word run, and Python is the
    /// first operand after it, with options before each. An operand after an option may be that
    /// option's value, so each run word that may be the first operand counts (<c>uv --directory run
    /// run python -</c>), and so does each Python word that may be run's.
    /// </summary>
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

    // The operands from words[from] on that may be the first: each after an option, then the first
    // after an operand or none (--name=value names its value).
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

    // command -v or -V before the program only names it.
    private static bool LooksUp(IReadOnlyList<string> words, int program) =>
        words.Take(program).SkipWhile(word => CommandPosition.ProgramName(word) != "command").Skip(1)
            .TakeWhile(word => word.StartsWith('-')).Any(word => word.AsSpan(1).IndexOfAny('v', 'V') >= 0);

    private const int MaxCommandLineDepth = 8;

    /// <summary>One reading of one command line: its text, its commands, and whether it nests too deep to read.</summary>
    private sealed record CommandLine(string Text, List<ReadCommand> Commands, bool TooDeep);
}
