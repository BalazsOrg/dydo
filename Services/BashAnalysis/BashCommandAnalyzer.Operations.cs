namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>The file operations of one command.</summary>
public partial class BashCommandAnalyzer
{
    private static readonly HashSet<string> ShellInterpreters =
        new(StringComparer.OrdinalIgnoreCase) { "bash", "sh", "zsh" };

    // powerShell: the command runs in PowerShell, as a bash -c script never does.
    private void AnalyzeSubCommand(string command, BashAnalysisResult result, bool powerShell)
    {
        if (string.IsNullOrWhiteSpace(command))
            return;

        if (ReadAssignmentSource(command) is { } source)
        {
            AnalyzeSubCommand(source, result, powerShell);
            return;
        }

        var tokens = TokenizeCommand(command);
        if (tokens.Count == 0)
            return;

        var cmdName = tokens[0];

        if (TryAnalyzeShellC(tokens, result))
            return;

        AnalyzeSedCommand(cmdName, tokens, result);
        AnalyzeAwkCommand(cmdName, tokens, result);

        // Redirection operators apply to all commands
        AnalyzeRedirection(command, result, powerShell);

        if (AllCommands.TryGetValue(cmdName, out var opType))
            AddPathOperations(result, tokens.Skip(1), opType, cmdName);
        else
            AnalyzeUncertainCommand(cmdName, tokens, result);
    }

    [GeneratedRegex(@"^\$[A-Za-z_]\w*\s*=\s*(?<source>\S.*)$", RegexOptions.Singleline)]
    private static partial Regex VariableAssignmentRegex();

    private static readonly HashSet<string> ContentReaders = new(StringComparer.OrdinalIgnoreCase)
        { "get-content", "gc", "cat", "type", "select-string" };

    /// <summary>
    /// The read a PowerShell assignment makes (<c>$p = Get-Content notes.md</c>, spaced or not): its
    /// right side when that is a content reader, read on its own. Any other right side stays an unknown
    /// <c>$</c> command, flagged as an uncertain write. No PowerShell evaluation beyond this.
    /// </summary>
    private static string? ReadAssignmentSource(string command)
    {
        var assignment = VariableAssignmentRegex().Match(command);
        if (!assignment.Success)
            return null;

        var source = assignment.Groups["source"].Value;
        return TokenizeCommand(source) is [var reader, ..] && ContentReaders.Contains(reader) ? source : null;
    }

    private bool TryAnalyzeShellC(List<string> tokens, BashAnalysisResult result)
    {
        if (!ShellInterpreters.Contains(tokens[0]))
            return false;

        var cArgIndex = FindShellCArgument(tokens);
        if (cArgIndex < 0 || cArgIndex + 1 >= tokens.Count)
            return false;

        var innerCommand = tokens[cArgIndex + 1];
        foreach (var subCmd in SplitCommand(innerCommand))
            AnalyzeSubCommand(subCmd.Trim(), result, powerShell: false);
        AnalyzeRedirection(innerCommand, result, powerShell: false);
        return true;
    }

    private static void AnalyzeSedCommand(string cmdName, List<string> tokens, BashAnalysisResult result)
    {
        if (!cmdName.Equals("sed", StringComparison.OrdinalIgnoreCase))
            return;

        if (tokens.Any(t => t == "-i" || t.StartsWith("-i") || t == "--in-place"))
        {
            var lastToken = tokens.LastOrDefault();
            if (lastToken != null && !lastToken.StartsWith("-") && LooksLikePath(lastToken))
            {
                result.Operations.Add(new FileOperation
                {
                    Type = FileOperationType.Write,
                    Path = lastToken,
                    Command = "sed -i"
                });
            }
        }
        else
        {
            foreach (var file in ExtractPaths(tokens.Skip(1)))
            {
                result.Operations.Add(new FileOperation
                {
                    Type = FileOperationType.Read,
                    Path = file,
                    Command = "sed"
                });
            }
        }
    }

    private static void AnalyzeAwkCommand(string cmdName, List<string> tokens, BashAnalysisResult result)
    {
        if (!cmdName.Equals("awk", StringComparison.OrdinalIgnoreCase) &&
            !cmdName.Equals("gawk", StringComparison.OrdinalIgnoreCase))
            return;

        var inputFiles = ExtractPaths(tokens.Skip(1).Where(t => !t.StartsWith("'") && !t.StartsWith("\"")));
        foreach (var file in inputFiles)
        {
            result.Operations.Add(new FileOperation
            {
                Type = FileOperationType.Read,
                Path = file,
                Command = cmdName
            });
        }
    }

    /// <summary>
    /// When the command name is a variable ($CMD) or substitution (`cmd`), the actual
    /// command is unknown - flag path-like arguments as uncertain writes.
    /// </summary>
    private static void AnalyzeUncertainCommand(string cmdName, List<string> tokens, BashAnalysisResult result)
    {
        if (!cmdName.StartsWith('$') && !cmdName.StartsWith('`'))
            return;

        foreach (var path in ExtractPaths(tokens.Skip(1)))
        {
            result.Operations.Add(new FileOperation
            {
                Type = FileOperationType.Write,
                Path = path,
                Command = cmdName,
                IsUncertain = true
            });
        }
    }

    private static int FindShellCArgument(List<string> tokens)
    {
        for (int i = 1; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token == "-c")
                return i;
            // Combined flags: -xc, -exc, etc. - if starts with - (not --) and contains 'c'
            if (token.Length > 1 && token[0] == '-' && token[1] != '-' && token.Contains('c'))
                return i;
        }
        return -1;
    }

    private static void AddPathOperations(BashAnalysisResult result, IEnumerable<string> tokens, FileOperationType type, string cmdName)
    {
        var args = tokens.ToList();
        var paths = ExtractPaths(args).ToList();
        var destination = type == FileOperationType.Copy ? FindCopyDestination(args, paths, cmdName) : null;
        if (destination != null && !paths.Contains(destination))
            paths.Add(destination);

        foreach (var path in paths)
        {
            result.Operations.Add(new FileOperation
            {
                Type = type,
                Path = path,
                Command = cmdName,
                IsCopySource = destination != null && path != destination
            });
        }
    }

    // The flags that name a copy's destination, per command. Without one, a copy writes its last
    // path; robocopy its second (`robocopy <src> <dst> [files]`).
    private static readonly Dictionary<string, string[]> CopyTargetFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cp"] = ["-t", "--target-directory"],
        ["copy-item"] = ["-destination"],
        ["ci"] = ["-destination"],
        ["cpi"] = ["-destination"],
    };

    private static string? FindCopyDestination(List<string> args, List<string> paths, string cmdName)
    {
        var flags = CopyTargetFlags.GetValueOrDefault(cmdName, []);
        for (var i = 0; i < args.Count; i++)
        {
            var flagged = FlagValue(args, i, flags);
            if (flagged != null)
                return flagged;
        }

        var index = cmdName.Equals("robocopy", StringComparison.OrdinalIgnoreCase) ? 1 : paths.Count - 1;
        return paths.ElementAtOrDefault(index);
    }

    private static string? FlagValue(List<string> args, int i, string[] flags)
    {
        foreach (var flag in flags)
        {
            if (args[i].Equals(flag, StringComparison.OrdinalIgnoreCase))
                return args.ElementAtOrDefault(i + 1);
            if (args[i].StartsWith(flag + "=", StringComparison.OrdinalIgnoreCase))
                return args[i][(flag.Length + 1)..];
        }
        return null;
    }

    private static readonly HashSet<string> ShellOperators =
        ["|", ">", ">>", "<", "<<", "&&", "||", ";", "&", "2>", "2>>", "&>", "|&"];

    private static bool IsShellOperator(string token) => ShellOperators.Contains(token);

    private static readonly HashSet<string> KnownExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".json", ".yaml", ".yml", ".xml", ".md", ".env", ".sh", ".ps1", ".py", ".cs", ".js", ".ts" };

    private static readonly HashSet<string> SensitiveNames = new(StringComparer.OrdinalIgnoreCase)
        { ".env", ".npmrc", ".pypirc", "secrets", "credentials", "config", "passwd", "shadow" };

    private static bool IsDigitColonPattern(string value)
    {
        foreach (var c in value)
        {
            if (c != ':' && !char.IsDigit(c))
                return false;
        }
        return value.Contains(':');
    }

    private static bool HasKnownExtension(string value)
    {
        var dot = value.LastIndexOf('.');
        return dot >= 0 && KnownExtensions.Contains(value[dot..]);
    }

    private static bool HasSensitiveName(string value)
    {
        foreach (var name in SensitiveNames)
        {
            if (value.Contains(name, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsNotPathPrefix(string value)
    {
        if (value.StartsWith('-') || value.StartsWith("&") || value.StartsWith("2>"))
            return true;
        if (int.TryParse(value, out _))
            return true;
        return false;
    }

    private static bool HasPathIndicators(string value)
    {
        return value.Contains('/') || value.Contains('\\') || (value.Contains('.') && !value.StartsWith("."));
    }

    private static bool LooksLikePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (IsNotPathPrefix(value))
            return false;

        if (HasPathIndicators(value) || HasKnownExtension(value) || HasSensitiveName(value))
            return true;

        if (value.AsSpan().IndexOfAny("[]{}") >= 0 || IsDigitColonPattern(value))
            return false;

        return !value.Contains(' ') && value.Length < 100;
    }
}
