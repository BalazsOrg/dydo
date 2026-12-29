namespace DynaDocs.Services;

using System.Text.RegularExpressions;

internal sealed partial class InstallCommandAnalysis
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
            if (manager is not ("pnpm" or "npm" or "yarn" or "bun" or "dotnet" or "dnx"))
                continue;

            var args = new PackageArguments(manager);
            var complete = TryReadArguments(command, program, out var words);
            args.Read(words);
            if (manager == "dotnet" && args.Verb is not (Operation.Restore or Operation.Add or Operation.DotnetAdd))
                continue;

            var start = command.WordRanges[program].Start.Value;
            if (args.Warns(complete))
                result._warnings.Add(start..args.VerbEnd);
            else if (!reading.Failed && complete && args.CanClearWarning)
                result._resolved.Add(start);
        }
        return result;
    }

    private static bool TryReadArguments(ShellReader.Command command, int program,
        out List<(string Text, int End)> words)
    {
        words = [];
        var text = command.Source.Text;
        var end = command.WordRanges[program].End.Value;
        // A leading NAME=$VALUE sets one variable, whatever it expands to.
        var assignments = command.Words.TakeWhile(word => word.Contains('=')).Count();
        var literal = command.Source.Posix ? PosixLiteral() : PowerShellLiteral();
        var complete = !command.HeaderExpansion
            && command.WordRanges.Skip(assignments).All(span => literal.IsMatch(text[span]));
        foreach (var (span, word) in ArgumentSpans(command, program).OrderBy(part => part.Span.Start.Value))
        {
            var start = span.Start.Value;
            if (start < end)
            {
                complete = false;
                continue;
            }

            var gap = text[end..start].TrimStart(' ', '\t');
            if (gap.Length != 0 && (word != null || !ReadFoldedNumbers(gap, text, start, words)))
                complete = false;
            end = span.End.Value;
            if (word != null)
                words.Add((word, end));
        }

        while (end < text.Length && text[end] is ' ' or '\t')
            end++;
        return complete && (end == text.Length || text[end] is ';' or '|' or '&' or '\n' or '\r' or ')' or '#');
    }

    // One word that reaches the program as one argument. An unquoted glob, brace or variable, a
    // substitution, "$@" or "${array[@]}" can drop it or add others. A tilde or a plain variable in
    // double quotes, with or without a literal default, always gives one argument.
    [GeneratedRegex("""^(?:'[^']*'|"(?:[^"\\$`]|\\[^\r\n]|\$(?=[A-Za-z_])|\$\{[A-Za-z_]\w*(?::?[-=][^"'\\$`{}]*)?\})*"|\\[^\r\n]|[^'"\\$`*?\[{}])*\z""")]
    private static partial Regex PosixLiteral();

    // PowerShell also reads curly quotes, splats, groups and --%, and can end an argument at its closing quote.
    // Windows PowerShell drops an empty argument, so a quoted variable is no proof of one there.
    [GeneratedRegex("""^(?:'[^'\u2018-\u201E]*'|"[^"$`^%\u2018-\u201E]*"|[^'"$`^%@,(){}\u2018-\u201E](?:'[^'\u2018-\u201E]*'|"[^"$`^%\u2018-\u201E]*"|[^'"$`^%@,(){}\u2018-\u201E])*)\z""")]
    private static partial Regex PowerShellLiteral();

    private static IEnumerable<(Range Span, string? Word)> ArgumentSpans(ShellReader.Command command, int program)
    {
        var from = command.WordRanges[program].End.Value;
        for (var i = program + 1; i < command.Words.Count; i++)
            yield return (command.WordRanges[i], command.Words[i]);

        foreach (var target in command.RedirectTargets)
        {
            if (target.Range.Start.Value < from)
                continue;
            var prefix = target.Operator.TrimEnd('<', '>', '&', '|');
            var start = target.Range.Start.Value + prefix.Length;
            yield return (start..target.Range.End, null);
        }

        foreach (var body in command.Bodies)
        {
            if (body.Kind != ShellReader.BodyKind.HereWord || body.Whole.Start.Value < from)
                continue;
            var text = command.Source.Text;
            var end = body.Whole.Start.Value;
            while (end > from && text[end - 1] is ' ' or '\t')
                end--;
            if (end >= from + 3 && text.AsSpan(end - 3, 3).SequenceEqual("<<<"))
                yield return ((end - 3)..body.Whole.End, null);
        }
    }

    // The reader folds a number touching a redirect into it, even one that is an argument ('2'>log,
    // 2&>log) or the previous redirect's target (2>&1>log). Only the first can be an argument.
    private static bool ReadFoldedNumbers(string gap, string text, int redirect, List<(string Text, int End)> words)
    {
        var numbers = FoldedNumbers().Match(gap);
        if (!numbers.Success)
            return false;

        var first = numbers.Groups["first"];
        var end = redirect - gap.Length + first.Length;
        if (first.Success && (first.Value[0] is '\'' or '"' || text[end] == '&'))
            words.Add((first.Value.Trim('\'', '"'), end));
        return true;
    }

    [GeneratedRegex("""^(?<first>[0-9]+|'[0-9]+'|"[0-9]+")?(?:(?:&>>?|<[>&]?|>[>&|]?)[ \t]*(?:[0-9]+|'[0-9]+'|"[0-9]+"))*\z""")]
    private static partial Regex FoldedNumbers();

    private enum Operation { Other, Run, Restore, Ci, Install, Add, DotnetAdd }

    private sealed class PackageArguments(string manager)
    {
        public Operation? Verb { get; private set; }
        public int VerbEnd { get; private set; }
        public bool CanClearWarning => !_ambiguous && Verb is Operation.Run or Operation.Restore
            or Operation.Ci or Operation.Install or Operation.DotnetAdd;
        private bool _ambiguous;
        private string _group = "";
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
                else if (Verb == null && manager == "yarn" && word is "global" or "workspace")
                    at += word == "workspace" ? 1 : 0;
                else if (Verb == null && manager == "dotnet" && word is "package" or "tool")
                    _group = word + " ";
                else if (Verb == null)
                {
                    VerbEnd = end;
                    Verb = Classify(word);
                }
                else
                    _operands.Add(word);
            }
        }

        private Operation Classify(string word) => (manager, _group + word.ToLowerInvariant()) switch
        {
            ("dotnet", "restore") => Operation.Restore,
            ("dotnet", "add") => Operation.DotnetAdd,
            ("dotnet", "package add" or "package update" or "tool exec" or "tool execute") or ("dnx", _) => Operation.Add,
            ("npm", "ci") => Operation.Ci,
            (_, "run" or "run-script" or "test" or "t") => Operation.Run,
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

            if (Verb == null && manager == "npm" && next is "true" or "false")
            {
                _options.Add((word, next));
                _ambiguous |= !IsFlag(word);
                return at + 1;
            }

            _options.Add((word, null));
            if (Verb == null && !IsFlag(word))
            {
                _ambiguous = true;
                if (next != null && !next.StartsWith('-') && Classify(next) is Operation.Other or Operation.Run)
                    return at + 1;
            }
            return at;
        }

        private bool IsFlag(string option) => option is "-r" or "--recursive" or "--workspace-root"
            or "-g" or "--global" or "--silent" or "--offline" or "--frozen-lockfile"
            || option == "-w" && manager == "pnpm";

        private bool TakesValue(string option) => option switch
        {
            "-v" or "-r" => Verb == Operation.Restore,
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
            Operation.Restore => !complete || _options.Any(option => option switch
                {
                    ("--locked-mode", null) => false,
                    ("-v" or "-r", var value) => !IsPath(value),
                    _ => true
                }) || _operands.Count > 1
                || _operands.Any(word => !IsPath(word)),
            Operation.Ci => !complete || _operands.Count != 0 || _options.Count(o => o.Name == "--cache") > 1
                || _options.Any(option => option switch
                {
                    ("--ignore-scripts" or "--no-audit" or "--no-fund" or "--prefer-offline", null) => false,
                    ("--cache", var path) => !IsPath(path),
                    _ => true
                }),
            Operation.Install => !complete || _operands.Count != 0 || UnsafeInstallOptions(),
            Operation.DotnetAdd => !complete || !IsProjectReference(),
            Operation.Add => true,
            _ => false
        };

        private bool IsProjectReference() =>
            _options.Count == 0 && _operands switch
            {
                ["reference", var target] => IsProject(target),
                [var source, "reference", var target] => IsProject(source) && IsProject(target),
                _ => false
            };

        private static bool IsProject(string word) => word.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);

        private bool UnsafeInstallOptions()
        {
            if (manager != "pnpm" || !_options.Any(option => option.Name == "--frozen-lockfile"))
                return _options.Any(option => option.Name is "-g" or "--global"
                    || TakesValue(option.Name) && !IsPath(option.Value));

            return _options.Any(option => option.Name switch
            {
                "--frozen-lockfile" or "--offline" or "--prefer-offline" or "--ignore-scripts" => option.Value != null,
                "--store-dir" or "--dir" or "-C" => !IsPath(option.Value),
                _ => true
            });
        }

        private static bool IsPath(string? word) => !string.IsNullOrEmpty(word) && !word.StartsWith('-');
    }
}
