namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>
/// Detects file operations in bash, zsh, PowerShell and cmd commands.
/// </summary>
public partial class BashCommandAnalyzer : IBashCommandAnalyzer
{
    private readonly ShellDialect _shell;

    public BashCommandAnalyzer() : this(ShellDialect.Unknown)
    {
    }

    internal BashCommandAnalyzer(ShellDialect shell) => _shell = shell;

    internal static IEnumerable<string> SubstitutionBodies(string text)
    {
        var (paren, tick) = (-1, -1);
        for (var i = 0; i + 2 < text.Length; i++)
        {
            int body;
            int end;
            if (text[i] == '`')
                (body, end) = (i + 1, NextAt(text, '`', i + 1, ref tick));
            else if (text[i] == '$' && text[i + 1] == '(')
                (body, end) = (i + 2, NextAt(text, ')', i + 2, ref paren));
            else
                continue;
            if (end == text.Length || end == body)
                continue;
            yield return text[body..end];
            i = end;
        }
    }

    internal static bool ExpandsVariable(string text)
    {
        var brace = -1;
        for (var i = 0; i + 1 < text.Length; i++)
        {
            if (text[i] != '$')
                continue;
            if (char.IsAsciiLetter(text[i + 1]) || text[i + 1] == '_')
                return true;
            if (text[i + 1] == '{' && NextAt(text, '}', i + 2, ref brace) is var end && end < text.Length && end > i + 2)
                return true;
        }
        return false;
    }

    private static int NextAt(string text, char c, int from, ref int found)
    {
        if (found < from)
            found = text.IndexOf(c, from) is var at and >= 0 ? at : text.Length;
        return found;
    }

    [GeneratedRegex(@"base64\s+(-d|--decode)", RegexOptions.IgnoreCase)]
    private static partial Regex Base64DecodeRegex();

    [GeneratedRegex(@"xxd\s+-r|od\s+-A")]
    private static partial Regex HexDecodeRegex();

    [GeneratedRegex(@"^\s*(?:cd|Set-Location|sl|chdir|Push-Location|pushd)\s+(?:""([^""]+)""|'([^']+)'|(\S+))\s*(?:&&|;)\s*(.*)", RegexOptions.IgnoreCase)]
    private static partial Regex CdThenCommandRegex();

    public (bool IsMatch, string? CdPath, string? RestCommand) DetectNeedlessCd(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return (false, null, null);

        var match = CdThenCommandRegex().Match(command);
        if (!match.Success)
            return (false, null, null);

        var cdPath = match.Groups[1].Value;
        if (!match.Groups[1].Success)
            cdPath = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value;

        return (true, cdPath, match.Groups[4].Value.Trim());
    }

    public BashAnalysisResult Analyze(string command)
    {
        var result = new BashAnalysisResult();

        if (command is not { Length: > MaxCommandLength } && string.IsNullOrWhiteSpace(command))
            return result;

        var (isDangerous, reason) = CheckDangerousPatterns(command);
        if (isDangerous)
        {
            result.HasDangerousPattern = true;
            result.DangerousPatternReason = reason;
            return result;
        }

        var strippedCommand = StripCatHeredocs(command);

        var pieces = CodePieces(strippedCommand);
        List<CodePiece> searched = pieces is [var only] && only.Expanding == only.Code ? [Relieved(only.Code)] : pieces;
        CheckBypassAttempts(pieces, searched, string.Join("; ", searched.Select(piece => Layout(piece.Code))), result);

        foreach (var subCmd in pieces.SelectMany(piece => SplitCommand(piece.Code)))
            AnalyzeSubCommand(subCmd.Trim(), result, _shell == ShellDialect.PowerShell);

        pieces.ForEach(piece => AnalyzeCommandSubstitutions(piece.Expanding, result));

        return result;
    }

    private static CodePiece Relieved(string code)
    {
        var relieved = WithoutLiteralData(code);
        return new CodePiece(relieved, relieved);
    }

    private void AnalyzeCommandSubstitutions(string command, BashAnalysisResult result)
    {
        foreach (var inner in SubstitutionBodies(command))
        {
            foreach (var subCmd in SplitCommand(inner))
                AnalyzeSubCommand(subCmd.Trim(), result, _shell == ShellDialect.PowerShell);
        }
    }

    internal const string CheckTimeout = "The dangerous command check timed out. Run the same command again.";

    public (bool IsDangerous, string? Reason) CheckDangerousPatterns(string command)
    {
        if (command.Length > MaxCommandLength)
            return (true, CommandLengthReason);

        if (CommandLines(command, _shell).Lines.Any(line => line.TooDeep))
            return (true, TooComplex);

        try
        {
            foreach (var rule in DangerousRules)
            {
                if (RequiredText.MayMatch(command, rule.Required) && rule.IsMatch(command))
                    return (true, rule.Reason);
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return (true, CheckTimeout);
        }
        return (false, null);
    }

    private static readonly (Func<string, bool, bool> Check, bool WithoutLiteralData, string Warning)[] BypassChecks = CreateBypassChecks();

    private static (Func<string, bool, bool> Check, bool WithoutLiteralData, string Warning)[] CreateBypassChecks() =>
    [
        ((code, _) => SubstitutionBodies(code).Any(), true, "Command contains command substitution - paths may be dynamic"),
        ((code, _) => Base64DecodeRegex().IsMatch(code), false, "Command contains base64 decode - potential obfuscation"),
        ((code, _) => HexDecodeRegex().IsMatch(code), false, "Command contains hex decode - potential obfuscation"),
        ((code, _) => ExpandsVariable(code), true, "Command contains variable expansion - paths may be dynamic"),
        ((code, separates) => separates || code.Contains("$'\\n'") || code.Contains("%0a"), false, "Command contains embedded newlines"),
    ];

    private static bool SeparatesCommandLines(string layout)
    {
        var lines = layout.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n', '\r');
        return lines.Where((line, i) => line.TrimStart() is [not '#', ..] || (i > 0 && lines[i - 1] is [.., '\\' or '`']))
            .Skip(1).Any();
    }

    private static void CheckBypassAttempts(List<CodePiece> pieces, List<CodePiece> searched, string layout, BashAnalysisResult result)
    {
        var separates = SeparatesCommandLines(layout);
        result.HasCommandLineBreak = separates;
        foreach (var (check, withoutLiteralData, warning) in BypassChecks)
        {
            if ((withoutLiteralData ? searched : pieces).Any(piece => check(piece.Expanding, separates)))
            {
                result.Warnings.Add(warning);
                result.HasBypassAttempt = true;
            }
        }
    }
}
