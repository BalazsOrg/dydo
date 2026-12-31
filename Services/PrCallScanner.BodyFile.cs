namespace DynaDocs.Services;

using System.Text.RegularExpressions;

internal static partial class PrCallScanner
{
    public static string? BodyFileAt(string command, int launch, ShellDialect dialect = ShellDialect.Unknown)
    {
        var files = Readings(dialect, command)
            .Select(posix => BodyFileIn(ShellReader.Read(command, posix), launch, posix))
            .Distinct()
            .ToList();
        return files is [{ } file] ? file : null;
    }

    private static string? BodyFileIn(ShellReader.Reading reading, int launch, bool posix)
    {
        if (reading.Failed || reading.Substitutions.Count > 0 || reading.Commands is not [var call]
            || call.Source != reading.Source || !IsLone(call, launch, posix) || PlainOperand(call, posix) is not { } file)
            return null;
        return Path.IsPathFullyQualified(file) || !Path.IsPathRooted(file) ? file : null;
    }

    private static bool IsLone(ShellReader.Command call, int launch, bool posix)
    {
        var text = call.Source.Text;
        return call.WordRanges is [var first, ..] && first.Start.Value == launch
            && call.Redirections.Count == 0 && call.RedirectTargets.Count == 0 && call.Stdin.Count == 0 && call.Bodies.Count == 0
            && BlanksRegex().IsMatch(text[..launch]) && BlanksRegex().IsMatch(text[call.WordRanges[^1].End.Value..])
            && ExpandsNothing(call.Source, posix);
    }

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

    [GeneratedRegex(@"^[A-Za-z0-9._+/ -]+\z")]
    private static partial Regex PosixLiteralRegex();

    [GeneratedRegex(@"^(?:[A-Za-z]:[\\/])?[A-Za-z0-9._+/\\ -]+\z")]
    private static partial Regex PowerShellLiteralRegex();

    [GeneratedRegex(@"^[ \t\n]*\z")]
    private static partial Regex BlanksRegex();

    [GeneratedRegex(@"[$`*?\[{}~()\\]")]
    private static partial Regex PosixUnquotedExpansionRegex();

    [GeneratedRegex(@"[$`\\]")]
    private static partial Regex PosixQuotedExpansionRegex();

    [GeneratedRegex(@"[$@`(){},%]")]
    private static partial Regex PowerShellUnquotedExpansionRegex();

    [GeneratedRegex(@"[$@`]")]
    private static partial Regex PowerShellQuotedExpansionRegex();
}
