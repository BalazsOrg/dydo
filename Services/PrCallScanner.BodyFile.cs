namespace DynaDocs.Services;

using System.Text.RegularExpressions;

// The body file a lone gh pr create names, when the guard may read it (DYD-639).
internal static partial class PrCallScanner
{
    /// <summary>
    /// The body file of the <c>gh pr create</c> call launched at <paramref name="launch"/> in
    /// <paramref name="command"/> (DYD-639): its last <c>--body-file</c> or <c>-F</c>, as gh takes it,
    /// or null when the guard may not read it. The guard emulates no shell; it reads an allowlist.
    /// Every reading of the whole line must finish, hold the call at <paramref name="launch"/> as its
    /// one command (<see cref="IsLone"/>), and name the same operand written plainly
    /// (<see cref="PlainOperand"/>). Then nothing else in the line can change that file before gh
    /// opens it. Anything else reads as null, so a check that needs the body keeps its warning.
    /// </summary>
    public static string? BodyFileAt(string command, int launch, ShellDialect dialect = ShellDialect.Unknown)
    {
        var files = Readings(dialect, command)
            .Select(posix => BodyFileIn(ShellReader.Read(command, posix), launch, posix))
            .Distinct()
            .ToList();
        return files is [{ } file] ? file : null;
    }

    // On Windows a path rooted at no drive opens on the shell's current drive, so it is never read there.
    private static string? BodyFileIn(ShellReader.Reading reading, int launch, bool posix)
    {
        if (reading.Failed || reading.Substitutions.Count > 0 || reading.Commands is not [var call]
            || call.Source != reading.Source || !IsLone(call, launch, posix) || PlainOperand(call, posix) is not { } file)
            return null;
        return Path.IsPathFullyQualified(file) || !Path.IsPathRooted(file) ? file : null;
    }

    /// <summary>
    /// Whether <paramref name="call"/>, the line's one command, is all the line runs (DYD-639 ruling
    /// 7): it starts at <paramref name="launch"/> with only blanks before it and after its last word,
    /// so nothing is joined to it; it takes no redirection, heredoc or here-string; and no word in the
    /// line may expand (<see cref="ExpandsNothing"/>). A launch may sit on a leading assignment or
    /// <c>env</c> (DYD-736), so this check does not rule those out: <see cref="PlainOperand"/> does,
    /// by reading a file only when the call's first word is <c>gh</c> (DYD-731 Option A).
    /// </summary>
    private static bool IsLone(ShellReader.Command call, int launch, bool posix)
    {
        var text = call.Source.Text;
        return call.WordRanges is [var first, ..] && first.Start.Value == launch
            && call.Redirections.Count == 0 && call.RedirectTargets.Count == 0 && call.Stdin.Count == 0 && call.Bodies.Count == 0
            && BlanksRegex().IsMatch(text[..launch]) && BlanksRegex().IsMatch(text[call.WordRanges[^1].End.Value..])
            && ExpandsNothing(call.Source, posix);
    }

    /// <summary>
    /// Whether no word in the line may expand (DYD-639 ruling, points 5 and 7): into more arguments,
    /// which could hand gh a later body file, or into commands. It reads the raw text with
    /// single-quoted text masked, split at double quotes. bash expands an unquoted <c>$</c>, backtick,
    /// glob, brace or tilde, and a <c>$</c> or backtick in double quotes. PowerShell passes a
    /// variable, a splat, a group or a comma list as many arguments, runs a variable's methods, and
    /// passes <c>--%</c> the rest unread, so no <c>$</c> or <c>@</c> may stand outside single quotes.
    /// A backslash or backtick leaves the quoting unknown, so it counts too.
    /// </summary>
    private static bool ExpandsNothing(ShellReader.Scope source, bool posix)
    {
        var raw = source.Text.ToCharArray();
        foreach (var quote in source.SingleQuotes)
            Array.Fill(raw, '_', quote.Start.Value, Math.Min(quote.End.Value, raw.Length) - quote.Start.Value);

        var pieces = new string(raw).Split((posix ? "\"" : "\"“”„").ToCharArray());
        var (unquoted, quoted) = posix
            ? (PosixUnquotedExpansionRegex(), PosixQuotedExpansionRegex())
            : (PowerShellUnquotedExpansionRegex(), PowerShellQuotedExpansionRegex());
        return pieces.Length % 2 == 1 && !pieces.Where((piece, i) => (i % 2 == 0 ? unquoted : quoted).IsMatch(piece)).Any();
    }

    private static string? PlainOperand(ShellReader.Command call, bool posix)
    {
        var words = call.Words;
        if (CommandPosition.ProgramName(words[0]) != "gh")
            return null;

        var rest = words.Skip(1).ToList();
        var sub = GhSubcommand(rest, "pr", "api");
        if (sub < 0 || !rest[sub].Equals("pr", StringComparison.OrdinalIgnoreCase))
            return null;

        var parsed = Parse(rest[(sub + 1)..], PrOptions);
        if (parsed.Positionals.FirstOrDefault() is not { } verb || !verb.Equals("create", StringComparison.OrdinalIgnoreCase) || parsed.Help)
            return null;

        var last = parsed.Options.FindLastIndex(o => o.Name == "body-file");
        if (last < 0)
            return null;
        var file = parsed.Options[last];
        var at = sub + 2 + file.Word;
        return at < words.Count && IsWrittenPlainly(call, at, file.Value, posix) ? file.Value : null;
    }

    /// <summary>
    /// Whether the word at <paramref name="at"/>, which ends in the operand <paramref name="value"/>,
    /// is written as its reading decodes it: the flag (<c>--body-file=</c>, or short flags with no
    /// <c>=</c>, since gh drops one <c>=</c> after a short flag and the reader every one), then the
    /// operand bare or wholly in one pair of quotes, of the reading's literal characters (<see cref="PosixLiteralRegex"/>,
    /// <see cref="PowerShellLiteralRegex"/>). The reader splits a word at a brace, a parenthesis, a
    /// carriage return or any Unicode space, where bash does not, so the word must also stand between
    /// a blank and a blank or the line's end.
    /// </summary>
    private static bool IsWrittenPlainly(ShellReader.Command call, int at, string value, bool posix)
    {
        var flag = call.Words[at][..^value.Length];
        var written = call.RawWord(at);
        var operand = written.StartsWith(flag, StringComparison.Ordinal) ? written[flag.Length..] : null;
        var (text, range) = (call.Source.Text, call.WordRanges[at]);
        return (flag == "--body-file=" || !flag.Contains('='))
            && (operand == value || operand == $"'{value}'" || operand == $"\"{value}\"")
            && (posix ? PosixLiteralRegex() : PowerShellLiteralRegex()).IsMatch(value)
            && text[range.Start.Value - 1] is ' ' or '\t'
            && (range.End.Value == text.Length || text[range.End.Value] is ' ' or '\t' or '\n');
    }

    // A plainly written body file's characters (DYD-639 ruling): letters, digits, . _ - + / and,
    // quoted, space. PowerShell also takes \ and a leading drive; in bash a backslash escapes.
    [GeneratedRegex(@"^[A-Za-z0-9._+/ -]+\z")]
    private static partial Regex PosixLiteralRegex();

    [GeneratedRegex(@"^(?:[A-Za-z]:[\\/])?[A-Za-z0-9._+/\\ -]+\z")]
    private static partial Regex PowerShellLiteralRegex();

    // The blanks a lone call may stand between (DYD-639 ruling 7).
    [GeneratedRegex(@"^[ \t\n]*\z")]
    private static partial Regex BlanksRegex();

    // What may add arguments or run commands, outside and inside double quotes (DYD-639 ruling, points 5 and 7).
    [GeneratedRegex(@"[$`*?\[{}~()\\]")]
    private static partial Regex PosixUnquotedExpansionRegex();

    [GeneratedRegex(@"[$`\\]")]
    private static partial Regex PosixQuotedExpansionRegex();

    [GeneratedRegex(@"[$@`(){},%]")]
    private static partial Regex PowerShellUnquotedExpansionRegex();

    [GeneratedRegex(@"[$@`]")]
    private static partial Regex PowerShellQuotedExpansionRegex();
}
