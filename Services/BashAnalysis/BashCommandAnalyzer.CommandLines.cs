namespace DynaDocs.Services;

/// <summary>The command lines a command runs, read as its shell reads them.</summary>
public partial class BashCommandAnalyzer
{
    /// <summary>
    /// One command as its shell reads it: its words, and whether something feeds its stdin, a heredoc
    /// or here-string, or in a line from <see cref="MarkFeeds"/> a pipe or a &lt; redirection.
    /// </summary>
    private sealed record ReadCommand(IReadOnlyList<string> Words, bool Fed);

    // Takes the marks MarkFeeds wrote out of the command's words, so its program and its script read
    // as the line has them.
    private static ReadCommand Unmark(ShellReader.Command command)
    {
        var piped = command.Words is [PipeMark, ..];
        var redirected = command.Words.RemoveAll(word => word == RedirectMark) > 0;
        if (piped)
            command.Words.RemoveAt(0);
        return new ReadCommand(command.Words, piped || redirected || command.Stdin.Count > 0);
    }

    /// <summary>
    /// The command lines a command line runs, read as its shell reads them (<see cref="ShellReader"/>;
    /// both ways when the shell is unknown): one per reading of each. Quotes, comments, heredoc and
    /// here-string bodies are no commands. The command string a shell, eval or env -S is given
    /// (<see cref="CommandPosition.ScriptOf"/>), the heredoc or here-string a shell given none reads,
    /// and a bash backtick substitution are command lines of their own. <c>Uncertain</c> when a
    /// reading cannot finish, a command string is encoded, a shell reads a pipe the line does not
    /// show, or nesting passes the limit. A line past the limit, or past the reading's budget, is too
    /// deep and holds no commands (DYD-723).
    /// </summary>
    private static (List<CommandLine> Lines, bool Uncertain) CommandLines(string command, ShellDialect dialect)
    {
        var reading = new CommandLineReading(command.Length);
        var uncertain = ReadCommandLines(command, dialect, 0, reading);
        return (reading.Lines, uncertain);
    }

    /// <summary>
    /// The lines one reading of a command's lines holds so far, and what it may still read: each line
    /// once, by its text, dialect and level, however many readings run it, and in all about the
    /// command read both ways and a line as long at each level below it, with room for a short chain
    /// of cmd. cmd reads its command string both ways, so each level of cmd doubled the readings and a
    /// chain of them was read 2^9 times; each is read once now, but a long chain of cmd, or of text the
    /// two ways read apart, still reads more each level and stops at the budget (DYD-723).
    /// </summary>
    private sealed class CommandLineReading(int length)
    {
        public List<CommandLine> Lines { get; } = [];
        public HashSet<(string Text, ShellDialect Dialect, int Depth)> Read { get; } = [];
        public long Budget { get; set; } = (MaxCommandLineDepth + 2L) * length + 4_096;
    }

    private static bool ReadCommandLines(string text, ShellDialect dialect, int depth, CommandLineReading lines)
    {
        if (!lines.Read.Add((text, dialect, depth)))
            return false;
        bool[] readings = dialect switch
        {
            ShellDialect.Posix => [true],
            ShellDialect.PowerShell => [false],
            _ => [true, false],
        };
        lines.Budget -= readings.Length * text.Length;
        if (depth > MaxCommandLineDepth || lines.Budget < 0)
        {
            lines.Lines.Add(new CommandLine(text, [], TooDeep: true));
            return true;
        }

        var uncertain = false;
        foreach (var posix in readings)
        {
            var reading = ShellReader.Read(text, posix);
            lines.Lines.Add(new CommandLine(text, [.. reading.Commands.Select(Unmark)], reading.TooDeep));
            uncertain |= reading.Failed;
            foreach (var substitution in reading.Substitutions)
                uncertain |= ReadCommandLines(substitution, ShellDialect.Posix, depth + 1, lines);
            foreach (var command in reading.Commands)
                uncertain |= ReadRunLines(command, depth, lines);
        }

        return uncertain;
    }

    // The command lines one command runs: its command string, or the stdin bodies a shell reads.
    private static bool ReadRunLines(ShellReader.Command command, int depth, CommandLineReading lines)
    {
        if (ProgramCall(command.Words) is not { } call)
            return false;
        if (CommandPosition.ScriptOf(call.Program, call.Arguments) is { } script)
            return script.Encoded || ReadCommandLines(script.Text, script.Dialect, depth + 1, lines);
        if (StdinShellDialect(call.Program, call.Arguments) is not { } dialect)
            return false;

        var uncertain = command.Stdin.Count == 0;
        foreach (var body in command.Stdin)
            uncertain |= ReadCommandLines(body, dialect, depth + 1, lines);
        return uncertain;
    }

    // The dialect of a shell that reads its commands from stdin, or null for any other program.
    private static ShellDialect? StdinShellDialect(string program, List<string> rest)
    {
        if (CommandPosition.PosixShells.Contains(program))
            return CommandPosition.PosixShellString(rest) == null ? ShellDialect.Posix : null;
        if (program is not ("pwsh" or "powershell"))
            return null;
        return CommandPosition.ReadPwsh(rest) is (CommandPosition.PwshMode.Command, [] or ["-"]) or (CommandPosition.PwshMode.Positional, [])
            ? ShellDialect.PowerShell
            : null;
    }

    /// <summary>A command's program name and the words after it, past assignments and runners; null when it has none.</summary>
    private static (string Program, List<string> Arguments)? ProgramCall(IReadOnlyList<string> words)
    {
        var at = CommandPosition.Skip(words);
        return at < words.Count ? (CommandPosition.ProgramName(words[at]), words.Skip(at + 1).ToList()) : null;
    }

    // Whether a command the line runs, read both ways, meets isCall on its words, and whether the reading was certain.
    private static (bool Found, bool Uncertain) Runs(string command, Func<IReadOnlyList<string>, bool> isCall)
    {
        var (lines, uncertain) = CommandLines(command, ShellDialect.Unknown);
        return (lines.SelectMany(line => line.Commands).Any(command => isCall(command.Words)), uncertain);
    }

    // Written where a nudge's match starts; no command line holds it.
    private const string LaunchMark = "\u0001";
}
