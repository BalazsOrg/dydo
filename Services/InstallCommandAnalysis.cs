namespace DynaDocs.Services;

internal sealed class InstallCommandAnalysis
{
    private readonly HashSet<int> _resolved = [];
    private readonly List<Range> _warnings = [];

    public bool Resolved(int program) => _resolved.Contains(program);

    public Range? FirstWarning(Func<int, bool> counts)
    {
        Range? first = null;
        foreach (var warning in _warnings)
            if ((first == null || warning.Start.Value < first.Value.Start.Value) && counts(warning.Start.Value))
                first = warning;
        return first;
    }

    public static InstallCommandAnalysis Read(string text, ShellDialect shell)
    {
        var result = ReadCommands(text, posix: shell != ShellDialect.PowerShell);
        if (shell == ShellDialect.Unknown)
        {
            var other = ReadCommands(text, posix: false);
            result._resolved.IntersectWith(other._resolved);
            result._warnings.AddRange(other._warnings);
        }
        return result;
    }

    private static InstallCommandAnalysis ReadCommands(string text, bool posix)
    {
        var result = new InstallCommandAnalysis();
        var reading = ShellReader.Read(text, posix);
        foreach (var command in reading.Commands)
        {
            if (!ReferenceEquals(command.Source.Text, text))
                continue;

            var program = CommandPosition.Skip(command.Words);
            if (program >= command.Words.Count)
                continue;

            var manager = command.Words[program].ToLowerInvariant();
            if (manager is not ("pnpm" or "npm" or "yarn" or "bun" or "dotnet"))
                continue;

            var args = new PackageArguments(manager);
            args.Read(Arguments(command, program));
            if (manager == "dotnet" && args.Verb != Operation.Restore)
                continue;

            var start = command.WordRanges[program].Start.Value;
            var complete = HasCommandBoundary(command);
            if (!reading.Failed && complete && args.HasKnownVerbPosition)
                result._resolved.Add(start);
            if (args.Warns(complete))
                result._warnings.Add(start..args.VerbEnd);
        }
        return result;
    }

    private static bool HasCommandBoundary(ShellReader.Command command)
    {
        if (!command.UncertainFeed)
            return true;

        var end = command.WordRanges[^1].End.Value;
        if (command.RedirectTargets.Count > 0)
            end = Math.Max(end, command.RedirectTargets[^1].Range.End.Value);
        var text = command.Source.Text;
        while (end < text.Length && text[end] is ' ' or '\t')
            end++;
        return end == text.Length || text[end] is ';' or '|' or '&' or '\n' or '\r' or ')' or '#';
    }

    private static List<(string Text, int End)> Arguments(ShellReader.Command command, int program)
    {
        var words = new List<(string Text, int End)>();
        var next = program + 1;
        foreach (var target in command.RedirectTargets)
        {
            var start = target.Range.Start.Value;
            if (start < command.WordRanges[program].End.Value)
                continue;

            var descriptor = target.Operator.TrimEnd('<', '>', '&', '|');
            if (descriptor.All(char.IsAsciiDigit))
                continue;

            while (next < command.Words.Count && command.WordRanges[next].Start.Value < start)
            {
                words.Add((command.Words[next], command.WordRanges[next].End.Value));
                next++;
            }
            words.Add((descriptor, start + descriptor.Length));
        }
        for (; next < command.Words.Count; next++)
            words.Add((command.Words[next], command.WordRanges[next].End.Value));
        return words;
    }

    private enum Operation { Other, Restore, Ci, Install, Add }

    private sealed class PackageArguments(string manager)
    {
        public Operation? Verb { get; private set; }
        public int VerbEnd { get; private set; }
        public bool HasKnownVerbPosition => Verb != null && !_ambiguous;
        private bool _ambiguous;
        private readonly List<string> _operands = [];
        private readonly List<(string Name, string? Value)> _options = [];

        public void Read(List<(string Text, int End)> words)
        {
            var options = true;
            for (var at = 0; at < words.Count; at++)
            {
                var (word, end) = words[at];
                if (options && word == "--")
                    options = false;
                else if (options && word.StartsWith('-'))
                    at = ReadOption(words, at);
                else if (Verb == null)
                {
                    VerbEnd = end;
                    Verb = Classify(word);
                }
                else
                    _operands.Add(word);
            }
        }

        private Operation Classify(string word) => (manager, word.ToLowerInvariant()) switch
        {
            ("dotnet", "restore") => Operation.Restore,
            ("npm", "ci") => Operation.Ci,
            (_, "install" or "i") => Operation.Install,
            (_, "add" or "dlx" or "create" or "update" or "up" or "upgrade" or "link") => Operation.Add,
            _ => Operation.Other
        };

        private int ReadOption(List<(string Text, int End)> words, int at)
        {
            var word = words[at].Text;
            var equals = word.IndexOf('=');
            if (equals >= 0)
            {
                _options.Add((word[..equals], word[(equals + 1)..]));
                return at;
            }

            var next = at + 1 < words.Count ? words[at + 1].Text : null;
            if (TakesValue(word) && IsPath(next))
            {
                _options.Add((word, next));
                return at + 1;
            }

            _options.Add((word, null));
            if (Verb == null && next != null && !next.StartsWith('-') && !IsFlag(word))
            {
                _ambiguous = true;
                if (Classify(next) == Operation.Other)
                    return at + 1;
            }
            return at;
        }

        private bool IsFlag(string option) => option is "-r" or "--recursive" or "--workspace-root"
            or "-g" or "--global" or "--silent" or "--offline" or "--frozen-lockfile"
            || option == "-w" && manager == "pnpm";

        private bool TakesValue(string option) => option switch
        {
            "--store-dir" => manager == "pnpm",
            "--cache" or "-w" => manager == "npm",
            "--loglevel" => Verb == null && manager == "npm",
            "--cwd" => Verb == null && manager == "yarn",
            "-C" or "-F" or "--filter" or "--dir" or "--prefix" or "--workspace"
                or "--reporter" or "--config" or "--registry" => true,
            _ => false
        };

        public bool Warns(bool complete) => Verb switch
        {
            Operation.Restore => !complete || _options.Count != 0 || _operands.Count > 1
                || _operands.Any(word => !IsPath(word)),
            Operation.Ci => !complete || _operands.Count != 0 || _options.Count > 1
                || _options.Any(option => option.Name != "--cache" || !IsPath(option.Value)),
            Operation.Install => !complete || _operands.Count != 0 || UnsafeInstallOptions(),
            Operation.Add => true,
            _ => false
        };

        private bool UnsafeInstallOptions()
        {
            if (manager != "pnpm" || !_options.Any(option => option.Name == "--frozen-lockfile"))
                return _options.Any(option => option.Name is "-g" or "--global"
                    || TakesValue(option.Name) && !IsPath(option.Value));

            return _options.Any(option => option.Name switch
            {
                "--frozen-lockfile" => option.Value != null,
                "--store-dir" or "--dir" or "-C" => !IsPath(option.Value),
                _ => true
            });
        }

        private static bool IsPath(string? word) => !string.IsNullOrEmpty(word) && !word.StartsWith('-');
    }
}
