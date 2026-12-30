namespace DynaDocs.Services;

/// <summary>The command lines a command runs, read as its shell reads them.</summary>
public partial class BashCommandAnalyzer
{
    private sealed record ReadCommand(IReadOnlyList<string> Words, bool Fed);

    private static ReadCommand Unmark(ShellReader.Command command)
    {
        var piped = command.Words is [PipeMark, ..];
        var redirected = command.Words.RemoveAll(word => word == RedirectMark) > 0;
        if (piped)
            command.Words.RemoveAt(0);
        return new ReadCommand(command.Words, piped || redirected || command.Stdin.Count > 0);
    }

    private static (List<CommandLine> Lines, bool Uncertain) CommandLines(string command, ShellDialect dialect)
    {
        var reading = new CommandLineReading(command.Length);
        var uncertain = ReadCommandLines(command, dialect, 0, reading);
        return (reading.Lines, uncertain);
    }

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

    private static (string Program, List<string> Arguments)? ProgramCall(IReadOnlyList<string> words)
    {
        var at = CommandPosition.Skip(words);
        return at < words.Count ? (CommandPosition.ProgramName(words[at]), words.Skip(at + 1).ToList()) : null;
    }

    private static (bool Found, bool Uncertain) Runs(string command, Func<IReadOnlyList<string>, bool> isCall)
    {
        var (lines, uncertain) = CommandLines(command, ShellDialect.Unknown);
        return (lines.SelectMany(line => line.Commands).Any(command => isCall(command.Words)), uncertain);
    }

    private const string LaunchMark = "\u0001";
}
