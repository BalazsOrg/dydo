namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>
/// Detects file operations in bash, zsh, PowerShell and cmd commands.
/// </summary>
public partial class BashCommandAnalyzer : IBashCommandAnalyzer
{
    // The shell the analysed command runs in; Unknown reads it as either.
    private readonly ShellDialect _shell;

    public BashCommandAnalyzer() : this(ShellDialect.Unknown)
    {
    }

    internal BashCommandAnalyzer(ShellDialect shell) => _shell = shell;

    // Bypass detection. The substitution and expansion searches are scans, not regexes: a regex search
    // restarts at each unclosed $( or ${ and looks for its closer to the end, quadratic (DYD-723).
    // Each scan finds the matches the regexes \$\([^)]+\)|`[^`]+` and \$[A-Za-z_]\w*|\$\{[^}]+\} find.

    /// <summary>
    /// The bodies of the <c>$( ... )</c> and backtick substitutions in the text, left to right: each
    /// opener to the first closer after it, with something between them. Each closer is looked for
    /// once, however many openers precede it.
    /// </summary>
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

    /// <summary>Whether the text expands a variable: a <c>$</c> before a name, or a <c>${ ... }</c> with something inside.</summary>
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

    // The first c at or after from, or the text's length when there is none. found holds the answer
    // to an earlier search from no later than from; it still holds when it lies at or after from.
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

    // Coaching: detect needless change-directory + command compounds.
    // Covers Bash `cd` and PowerShell forms (Set-Location, sl, chdir, Push-Location, pushd) -
    // all break Claude Code auto-approve when chained (`cd dir && cmd`, `Set-Location dir; cmd`).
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

        // Strip cat heredoc blocks - literal text, not shell code
        var strippedCommand = StripCatHeredocs(command);

        // A literal body only data commands read is neither expansion nor code, so each piece of code
        // is read on its own and only its expanding text is searched for bypasses (DYD-406), without
        // the single-quoted literal data of a command that is one piece, all code (DYD-422).
        var pieces = CodePieces(strippedCommand);
        List<CodePiece> searched = pieces is [var only] && only.Expanding == only.Code ? [Relieved(only.Code)] : pieces;
        CheckBypassAttempts(pieces, searched, string.Join("; ", searched.Select(piece => Layout(piece.Code))), result);

        foreach (var subCmd in pieces.SelectMany(piece => SplitCommand(piece.Code)))
            AnalyzeSubCommand(subCmd.Trim(), result, _shell == ShellDialect.PowerShell);

        // Analyze contents of command substitutions so hidden operations are detected, in literal
        // data too: it relieves the bypass only, never a path check (DYD-422).
        pieces.ForEach(piece => AnalyzeCommandSubstitutions(piece.Expanding, result));

        return result;
    }

    // The command's code with its literal data emptied. A command with a heredoc or here-string body
    // is searched whole, so no piece's state change, such as an alias, reaches another piece's data.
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

        // A command line nested past a bound, in a reading (ShellReader.MaxNesting) or in the command
        // lines it runs (MaxCommandLineDepth and the reading's budget), is not read to its end, so
        // nothing it says can be verified (DYD-723).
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

    // Each check reads the expanding text of each piece, a substitution or variable search without its
    // literal data (DYD-422); a line break counts only in the layout of the pieces, joined, where it
    // separates commands rather than sitting in quoted text, a body or literal data.
    private static readonly (Func<string, bool, bool> Check, bool WithoutLiteralData, string Warning)[] BypassChecks =
    [
        ((code, _) => SubstitutionBodies(code).Any(), true, "Command contains command substitution - paths may be dynamic"),
        ((code, _) => Base64DecodeRegex().IsMatch(code), false, "Command contains base64 decode - potential obfuscation"),
        ((code, _) => HexDecodeRegex().IsMatch(code), false, "Command contains hex decode - potential obfuscation"),
        ((code, _) => ExpandsVariable(code), true, "Command contains variable expansion - paths may be dynamic"),
        ((code, separates) => separates || code.Contains("$'\\n'") || code.Contains("%0a"), false, "Command contains embedded newlines"),
    ];

    // Whether more than one line of the layout holds a command. A blank or comment-only line, such as
    // the one a heredoc's trailing line break leaves, holds none unless the line before continues
    // into it (a trailing \ or `), where its # no longer starts a comment. A bare carriage return
    // ends a line too: pwsh 7.6.9 starts a statement after one (DYD-641).
    private static bool SeparatesCommandLines(string layout)
    {
        var lines = layout.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n', '\r');
        return lines.Where((line, i) => line.TrimStart() is [not '#', ..] || (i > 0 && lines[i - 1] is [.., '\\' or '`']))
            .Skip(1).Any();
    }

    private static void CheckBypassAttempts(List<CodePiece> pieces, List<CodePiece> searched, string layout, BashAnalysisResult result)
    {
        // The joined layout is shared by every piece; scanning it per body was quadratic.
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
