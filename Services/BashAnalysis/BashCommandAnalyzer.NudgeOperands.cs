namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>The bodies, tokens and operands the nudges' reading decides on.</summary>
public partial class BashCommandAnalyzer
{
    // Re-reading an executable string must not turn an originally unquoted match into data.
    // Unsupported concatenated strings stay counted even if the shell could eventually quote them.
    private static bool ScriptWordIsQuoted(ShellReader.Command command, int word)
    {
        var pattern = command.Source.Posix ? PosixScriptWordRegex() : PowerShellScriptWordRegex();
        return pattern.IsMatch(command.RawWord(word));
    }

    [GeneratedRegex("\\A(?:'[^']*'|\"(?:\\\\[\\s\\S]|[^\"\\\\])*\")\\z")]
    private static partial Regex PosixScriptWordRegex();

    [GeneratedRegex("\\A(?:'(?:''|[^'])*'|\"(?:`[\\s\\S]|\"\"|[^\"`])*\")\\z")]
    private static partial Regex PowerShellScriptWordRegex();

    private static bool BodyIsData(ShellReader.Body body) =>
        (body.Owner.Words is [var first, ..] && DataCommands.Contains(first))
        || (!body.Owner.Source.Posix && body.Kind == ShellReader.BodyKind.HereString
            && body.WordIndex == 0 && body.Owner.Words.Count == 1);

    private static bool BodyPositionIsData(ShellReader.Body body, int position)
    {
        if (BodySurface(body, position) is not { } surface)
            return false;
        var (raw, at) = surface;
        if (body.Kind == ShellReader.BodyKind.HereWord)
            return PosixScriptWordRegex().IsMatch(raw);
        if (body.Kind != ShellReader.BodyKind.HereString)
            return true;
        if (body.WordIndex < 0 || body.WordIndex >= body.Owner.WordRanges.Count
            || !body.Owner.WordRanges[body.WordIndex].Equals(body.Whole))
            return false;
        if (!body.Owner.Source.Posix)
            return true;
        return BashReadsAsWords(raw) && at >= 2 && at < raw.Length - 2
            && (raw[1] == '"' || raw[2..at].Count(c => c == '\'') % 2 == 0);
    }

    // Project only completed immediate tokens. In particular, the selected descendant marker is
    // replaced by its own edge's insertion site; child quotes never become parent quote state.
    private static (string Text, int Position)? BodySurface(ShellReader.Body body, int position)
    {
        var source = body.Owner.Source;
        if (!source.Contains(body.Whole) || !source.Contains(body.Content)
            || position < body.Content.Start.Value || position >= body.Content.End.Value)
            return null;
        // Heredocs need only provenance validation. Their Whole ranges overlap when one
        // command declares many bodies; copying those ranges would revisit every prefix.
        var surface = body.Kind == ShellReader.BodyKind.Heredoc ? null : new StringBuilder();
        var cursor = body.Whole.Start.Value;
        var projected = position - cursor;
        foreach (var edge in body.Expansions)
        {
            if (!ReferenceEquals(edge.Body, body) || RawToken(edge) is not { } token
                || token.Start.Value < cursor || token.Start.Value < body.Content.Start.Value
                || token.End.Value > body.Content.End.Value)
                return null;
            surface?.Append(source.Text, cursor, token.Start.Value - cursor);
            if (position >= token.Start.Value && position < token.End.Value)
                projected = surface?.Length ?? 0;
            else if (position >= token.End.Value)
                projected -= token.End.Value - token.Start.Value - 1;
            surface?.Append('x');
            cursor = token.End.Value;
        }
        surface?.Append(source.Text, cursor, body.Whole.End.Value - cursor);
        return (surface?.ToString() ?? "", projected);
    }

    private static bool CompletedExecution(ShellReader.Host edge)
    {
        if (!edge.Complete || !edge.Source.Contains(edge.Token) || !edge.Source.HasExecution(edge)
            || edge.Token.End.Value <= edge.Token.Start.Value)
            return false;
        if (edge.Child is { } child)
        {
            var opener = edge.Kind == ShellReader.ExecutionKind.Group && edge.Source.Text[edge.Token.Start.Value] == '(' ? 1 : 2;
            return edge.Kind != ShellReader.ExecutionKind.Backtick && edge.Capture == null && ReferenceEquals(child.Host, edge)
                && edge.Source.HasChild(child) && child.Start == edge.Token.Start.Value + opener
                && child.End + 1 == edge.Token.End.Value;
        }
        return edge.Kind == ShellReader.ExecutionKind.Backtick && edge.Capture is { } capture && ReferenceEquals(capture.Host, edge)
            && ReferenceEquals(capture.Source, edge.Source) && capture.Range.Start.Value == edge.Token.Start.Value + 1
            && capture.Range.End.Value == edge.Token.End.Value - 1;
    }

    private static Range? RawToken(ShellReader.Host edge)
    {
        if (!CompletedExecution(edge) || edge.Body is not { } body
            || !ReferenceEquals(body.Owner, edge.Command) || !body.HasExpansion(edge)
            || !edge.Command.HasBody(body) || edge.WordIndex != body.WordIndex)
            return null;
        if (ReferenceEquals(edge.Source, body.Owner.Source))
            return body.Kind == ShellReader.BodyKind.HereWord ? edge.Token : null;
        return ReferenceEquals(edge.Source, body.ExpansionSource) && ReferenceEquals(edge.Source.DerivedBody, body)
            ? body.Origins.RangeIn(body.Owner.Source, edge.Token) : null;
    }

    private static bool LiteralRedirect(ShellReader.Scope source, ShellReader.RedirectTarget target) =>
        source.Contains(target.Range) && (target.Operator is "<" or ">" or ">>" or "0<" or "1>" or "1>>")
        && target.Range.End.Value - target.Range.Start.Value >= target.Operator.Length
        && LiteralRedirectWordRegex().IsMatch(source.Text[target.Range][target.Operator.Length..]);

    [GeneratedRegex("\\A\\s*(?:'[^']*'|\"[^\"$`]*\"|[^\\s$`'\"()<>;&|]+)\\z")]
    private static partial Regex LiteralRedirectWordRegex();

    private static bool QuotedSearchPattern(ShellReader.Command command, int index, char quote)
    {
        if (index is not (2 or 4 or 5))
            return false;
        var prefix = command.Words.Take(index).ToArray();
        var tail = command.Words.Skip(index + 1).ToArray();
        return prefix switch
        {
            ["rg", "-n"] => quote == '\'' && RgPatternTail(tail),
            ["git", "grep", "-n", "-E"] or ["git", "grep", "-n", "-i", "-E"] => quote == '\'' && GitGrepPatternTail(tail),
            ["grep", "-iE"] => quote == '"' && tail.All(w => !w.StartsWith('-')),
            _ => false,
        };
    }

    private static bool RgPatternTail(string[] words)
    {
        var at = 0;
        while (at + 1 < words.Length && words[at] == "--glob")
            at += 2;
        return words.Skip(at).All(w => !w.StartsWith('-'));
    }

    private static bool GitGrepPatternTail(string[] words)
    {
        var at = words.Length > 0 && !words[0].StartsWith('-') ? 1 : 0;
        return at == words.Length || (words[at] == "--" && words.Skip(at + 1).All(w => !w.StartsWith('-')));
    }

    // Interpolation or concatenation is not a literal data operand. Its raw match stays counted.
    [GeneratedRegex("\\A(?:'[^']*'|\"[^\"$`]*\")\\z")]
    private static partial Regex LiteralNudgeQuoteRegex();

    [GeneratedRegex(@"(?:\A|[;\r\n])\s*Get-CimInstance\s+Win32_Process\s*\|\s*Where-Object\s*\{\s*(?:\$_\.CreationDate\s+-gt\s+\$cut\s+-or\s+)?(?:\$_\.CommandLine|\(\[string\]\$_\.CommandLine\))\s+-match\s+(?<operand>'[^']*'|""[^""$`]*"")\s*(?:-and\s+\$_\.Name\s+-notmatch\s+'bash'\s*)?\}", LinearIgnoreCase)]
    private static partial Regex ProcessFilterOperandRegex();
}
