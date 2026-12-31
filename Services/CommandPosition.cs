namespace DynaDocs.Services;

using System.Text.RegularExpressions;

internal static partial class CommandPosition
{
    private static readonly HashSet<string> Keywords =
        new(StringComparer.Ordinal) { "!", "if", "then", "else", "elif", "do", "while", "until", "call", "." };

    private static readonly Dictionary<string, HashSet<string>> Runners = new(StringComparer.Ordinal)
    {
        ["env"] = ["-u", "--unset", "-C", "--chdir"],
        ["command"] = [],
        ["builtin"] = [],
        ["exec"] = ["-a"],
        ["nohup"] = [],
        ["time"] = ["-f", "-o", "--format", "--output"],
        ["nice"] = ["-n", "--adjustment"],
        ["timeout"] = ["-s", "-k", "--signal", "--kill-after"],
        ["sudo"] = ["-u", "-g", "-C", "-h", "-p", "-r", "-t", "-U", "-D", "-R", "-T", "--user", "--group"],
        ["doas"] = ["-u", "-C"],
        ["xargs"] = ["-I", "-L", "-n", "-P", "-s", "-d", "-E", "-a", "--max-args", "--max-procs",
            "--delimiter", "--arg-file", "--max-lines", "--max-chars"],
        ["stdbuf"] = ["-i", "-o", "-e", "--input", "--output", "--error"],
        ["ionice"] = ["-c", "-n", "-p", "-P", "-u", "--class", "--classdata", "--pid", "--pgid", "--uid"],
        ["setsid"] = [],
        ["unbuffer"] = [],
        ["caffeinate"] = ["-t", "-w"],
        ["wsl"] = ["-d", "--distribution", "-u", "--user", "--cd"],
    };

    private static readonly HashSet<string> SshValueOptions =
        ["-B", "-b", "-c", "-D", "-E", "-e", "-F", "-I", "-i", "-J", "-L", "-l", "-m", "-O", "-o", "-P", "-p", "-Q", "-R", "-S", "-W", "-w"];

    private static readonly HashSet<string> WatchValueOptions = ["-n", "--interval", "-q", "--equexit", "-s", "--shotsdir"];

    public const string AllVariables = "*";

    internal static readonly HashSet<string> PosixShells = new(StringComparer.Ordinal) { "bash", "sh", "zsh", "dash", "ksh" };

    private static readonly HashSet<string> EnvelopeShells =
        new(StringComparer.Ordinal) { "bash", "sh", "zsh", "pwsh", "powershell" };

    private static readonly string[] PwshValueOptions =
        ["-executionpolicy", "-ep", "-ex", "-windowstyle", "-workingdirectory", "-wd", "-configurationname",
         "-version", "-inputformat", "-if", "-outputformat", "-of", "-settingsfile", "-psconsolefile", "-custompipename"];

    internal enum PwshMode
    {
        Command,

        Encoded,

        File,

        Positional,
    }

    public static int Skip(IReadOnlyList<string> words, List<(string Name, string Value)>? assignments = null, int from = 0, bool stopAtEnv = false)
    {
        var at = from;
        while (at < words.Count)
        {
            var name = ProgramName(words[at]);
            var assignment = AssignmentRegex().Match(words[at]);
            if (assignment.Success)
            {
                assignments?.Add((assignment.Groups["name"].Value, assignment.Groups["value"].Value));
                at++;
            }
            else if (Keywords.Contains(name))
                at++;
            else if (name == "env" && (stopAtEnv || EnvSplitString(words, at + 1) != null))
                break;
            else if (Runners.TryGetValue(name, out var valueOptions))
                at = SkipRunnerOptions(words, at + 1, valueOptions, takesOperand: name == "timeout", name == "env" ? assignments : null);
            else
                break;
        }

        return at;
    }

    private static int SkipRunnerOptions(IReadOnlyList<string> words, int at, HashSet<string> valueOptions, bool takesOperand,
        List<(string Name, string Value)>? envChanges = null)
    {
        while (at < words.Count && words[at].Length > 1 && words[at][0] == '-')
        {
            if (words[at] == "--")
                return at + 1 + (takesOperand ? 1 : 0);
            if (envChanges != null && EnvChange(words, at) is { } change)
                envChanges.Add((change, ""));
            at += valueOptions.Contains(words[at]) ? 2 : 1;
        }

        return at + (takesOperand ? 1 : 0);
    }

    private static string? SshCommand(IReadOnlyList<string> rest) =>
        WordsFrom(rest, SkipRunnerOptions(rest, SkipRunnerOptions(rest, 0, SshValueOptions, takesOperand: true), SshValueOptions, takesOperand: false));

    private static string? WordsFrom(IReadOnlyList<string> rest, int at) =>
        at < rest.Count ? string.Join(' ', rest.Skip(at)) : null;

    private static string? EnvChange(IReadOnlyList<string> words, int at) => words[at] switch
    {
        "-i" or "--ignore-environment" => AllVariables,
        "-u" or "--unset" => at + 1 < words.Count ? words[at + 1] : null,
        var word when word.StartsWith("--unset=", StringComparison.Ordinal) => word["--unset=".Length..],
        _ => null,
    };

    public static string? EnvSplitString(IReadOnlyList<string> rest, int from = 0)
    {
        var valueOptions = Runners["env"];
        for (var at = from; at < rest.Count && rest[at].Length > 1 && rest[at][0] == '-' && rest[at] != "--";
             at += valueOptions.Contains(rest[at]) ? 2 : 1)
        {
            var (split, next) = rest[at] switch
            {
                "-S" or "--split-string" => (at + 1 < rest.Count ? rest[at + 1] : "", at + 2),
                var word when word.StartsWith("--split-string=", StringComparison.Ordinal) => (word["--split-string=".Length..], at + 1),
                var word when word.StartsWith("-S", StringComparison.Ordinal) => (word[2..], at + 1),
                _ => ((string?)null, 0),
            };
            if (split != null)
                return string.Join(' ', rest.Skip(next).Prepend(split));
        }

        return null;
    }

    public static string ProgramName(string word)
    {
        var name = word[(word.LastIndexOfAny(['/', '\\']) + 1)..].ToLowerInvariant();
        return ExecutableSuffixRegex().Replace(name, "");
    }

    public static ShellScript? ScriptOf(string program, IReadOnlyList<string> rest)
    {
        if (program is "pwsh" or "powershell")
            return PwshScript(rest);
        var (text, dialect) = program switch
        {
            "cmd" => (CmdString(rest), ShellDialect.Unknown),
            "eval" => (EvalString(rest), ShellDialect.Posix),
            "env" => (EnvSplitString(rest), ShellDialect.Posix),
            "iex" or "invoke-expression" => (EvalString(rest), ShellDialect.PowerShell),
            "ssh" => (SshCommand(rest), ShellDialect.Posix),
            "watch" => (WordsFrom(rest, SkipRunnerOptions(rest, 0, WatchValueOptions, takesOperand: false)), ShellDialect.Posix),
            _ when PosixShells.Contains(program) => (PosixShellString(rest), ShellDialect.Posix),
            _ => (null, ShellDialect.Unknown),
        };
        return string.IsNullOrEmpty(text) ? null : new ShellScript(text, dialect);
    }

    public static ShellScript? ScriptOf(ShellReader.Command command, string marker)
    {
        var at = Skip(command.Words);
        if (at >= command.Words.Count)
            return null;
        var script = ScriptOf(ProgramName(command.Words[at]), command.Words.Skip(at + 1).ToList());
        if (script == null)
            return null;
        var words = Enumerable.Range(at + 1, command.Words.Count - at - 1)
            .Where(i => command.Words[i].Contains(marker, StringComparison.Ordinal)).ToArray();
        var offset = script.Text.IndexOf(marker, StringComparison.Ordinal);
        return words.Length == 1 && offset >= 0
            && script.Text.IndexOf(marker, offset + marker.Length, StringComparison.Ordinal) < 0
            && command.WordOrigins[words[0]].At(command.Words[words[0]].IndexOf(marker, StringComparison.Ordinal)) is { } source
            && ReferenceEquals(source.Source, command.Source)
            && source.Offset == command.WordRanges[words[0]].Start.Value
                + command.RawWord(words[0]).IndexOf(marker, StringComparison.Ordinal)
            ? script with { Origin = (command, words[0], offset, source) }
            : script;
    }

    private static ShellScript? PwshScript(IReadOnlyList<string> rest)
    {
        var (mode, tail) = ReadPwsh(rest);
        return mode switch
        {
            PwshMode.Encoded => new ShellScript("", ShellDialect.PowerShell, Encoded: true),
            PwshMode.File => null,
            _ when tail is [] or ["-"] => null,
            _ => new ShellScript(string.Join(' ', tail), ShellDialect.PowerShell),
        };
    }

    public static ShellScript? Envelope(IReadOnlyList<string> argv)
    {
        if (argv.Count < 3 || !EnvelopeShells.Contains(ProgramName(argv[0])))
            return null;

        var rest = argv.Skip(1).ToList();
        if (ProgramName(argv[0]) is "pwsh" or "powershell")
        {
            var (mode, tail) = ReadPwsh(rest);
            return mode == PwshMode.Command && tail.Count == 1 ? new ShellScript(tail[0], ShellDialect.PowerShell) : null;
        }

        var (commandMode, at) = PosixShellOperands(rest);
        return commandMode && at == rest.Count - 1 ? new ShellScript(rest[at], ShellDialect.Posix) : null;
    }

    public static string? CmdString(IReadOnlyList<string> rest)
    {
        var at = rest.ToList().FindIndex(word => CmdSwitchLength(word) > 0);
        return at < 0 ? null : string.Join(' ', rest.Skip(at + 1).Prepend(rest[at][CmdSwitchLength(rest[at])..]).Where(word => word.Length > 0));
    }

    private static int CmdSwitchLength(string word)
    {
        var slashes = word.StartsWith("//", StringComparison.Ordinal) ? 2 : 1;
        return word.Length > slashes && word[0] == '/' && char.ToLowerInvariant(word[slashes]) is 'c' or 'k' ? slashes + 1 : 0;
    }

    public static string? PosixShellString(IReadOnlyList<string> rest)
    {
        var (commandMode, at) = PosixShellOperands(rest);
        if (commandMode)
            return at < rest.Count ? rest[at] : "";
        return at < rest.Count ? "" : null;
    }

    private static (bool CommandMode, int At) PosixShellOperands(IReadOnlyList<string> rest)
    {
        var commandMode = false;
        var at = 0;
        while (at < rest.Count && rest[at].Length > 1 && rest[at][0] is '-' or '+' && rest[at] != "--")
        {
            var option = rest[at];
            commandMode |= option[0] == '-' && !option.StartsWith("--", StringComparison.Ordinal) && option.Contains('c');
            at += option is "-o" or "+o" or "-O" or "+O" or "--rcfile" or "--init-file" ? 2 : 1;
        }

        if (at < rest.Count && rest[at] == "--")
            at++;
        return (commandMode, at);
    }

    public static string? EvalString(IReadOnlyList<string> rest)
    {
        var words = rest.Count > 0 && IsPrefixOption(rest[0].ToLowerInvariant(), "-command") ? rest.Skip(1).ToList() : [.. rest];
        return words.Count == 0 ? null : string.Join(' ', words);
    }

    public static (PwshMode Mode, List<string> Tail) ReadPwsh(IReadOnlyList<string> rest)
    {
        var at = 0;
        while (at < rest.Count && rest[at].Length >= 2 && rest[at][0] is '-' or '/')
        {
            var option = "-" + rest[at][1..].ToLowerInvariant();
            var tail = rest.Skip(at + 1).ToList();
            if (IsPrefixOption(option, "-command"))
                return (PwshMode.Command, tail);
            if (option == "-ec" || IsPrefixOption(option, "-encodedcommand"))
                return (PwshMode.Encoded, tail);
            if (IsPrefixOption(option, "-file"))
                return (PwshMode.File, tail);
            at += PwshValueOptions.Any(value => value.StartsWith(option, StringComparison.Ordinal)) ? 2 : 1;
        }

        return (PwshMode.Positional, rest.Skip(at).ToList());
    }

    public static bool IsPrefixOption(string option, string name) =>
        option.Length >= 2 && name.StartsWith(option, StringComparison.Ordinal);

    [GeneratedRegex(@"^(?<name>[A-Za-z_][A-Za-z0-9_]*)=(?<value>.*)$", RegexOptions.Singleline)]
    private static partial Regex AssignmentRegex();

    [GeneratedRegex(@"\.(?:exe|cmd|bat|com|ps1)$")]
    private static partial Regex ExecutableSuffixRegex();
}
