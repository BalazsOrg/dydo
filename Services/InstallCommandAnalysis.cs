namespace DynaDocs.Services;

internal sealed class InstallCommandAnalysis
{
    private readonly HashSet<int> _parsed = [];
    private readonly List<Range> _warnings = [];

    public bool Parsed(int program) => _parsed.Contains(program);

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
        var result = new InstallCommandAnalysis();
        var certain = true;
        if (shell != ShellDialect.PowerShell)
            certain = result.ReadCommands(text, posix: true);
        if (shell != ShellDialect.Posix)
            certain &= result.ReadCommands(text, posix: false);
        if (!certain)
            result._parsed.Clear();
        return result;
    }

    private bool ReadCommands(string text, bool posix)
    {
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
            args.Read(command.Words, program + 1);
            if (manager == "dotnet" && args.Verb != "restore")
                continue;

            var start = command.WordRanges[program].Start.Value;
            _parsed.Add(start);
            if (args.Warns())
                _warnings.Add(start..command.WordRanges[args.VerbIndex].End.Value);
        }
        return !reading.Failed;
    }

    private sealed class PackageArguments(string manager)
    {
        public string? Verb { get; private set; }
        public int VerbIndex { get; private set; }
        private readonly List<string> _operands = [];
        private readonly List<(string Name, string? Value)> _options = [];

        public void Read(List<string> words, int at)
        {
            var options = true;
            for (; at < words.Count; at++)
            {
                var word = words[at];
                if (options && word == "--")
                    options = false;
                else if (options && word.StartsWith('-'))
                    at = ReadOption(words, at);
                else if (Verb == null)
                {
                    VerbIndex = at;
                    Verb = word.ToLowerInvariant();
                }
                else
                    _operands.Add(word);
            }
        }

        private int ReadOption(List<string> words, int at)
        {
            var word = words[at];
            var equals = word.IndexOf('=');
            if (equals >= 0)
                _options.Add((word[..equals], word[(equals + 1)..]));
            else if (TakesValue(word) && at + 1 < words.Count && IsPath(words[at + 1]))
                _options.Add((word, words[++at]));
            else
                _options.Add((word, null));
            return at;
        }

        private bool TakesValue(string option) => option switch
        {
            "--store-dir" => manager == "pnpm",
            "--cache" or "-w" => manager == "npm",
            "-C" or "-F" or "--filter" or "--dir" or "--prefix" or "--workspace"
                or "--reporter" or "--config" or "--registry" => true,
            _ => false
        };

        public bool Warns() => (manager, Verb) switch
        {
            ("dotnet", "restore") => _options.Count != 0 || _operands.Count > 1
                || _operands.Any(word => !IsPath(word)),
            ("npm", "ci") => _operands.Count != 0 || _options.Count > 1
                || _options.Any(option => option.Name != "--cache" || !IsPath(option.Value)),
            (_, "install" or "i") => _operands.Count != 0 || UnsafeInstallOptions(),
            (_, "add" or "dlx" or "create" or "update" or "up" or "upgrade" or "link") => true,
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
