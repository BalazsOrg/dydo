namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

internal static partial class PlainExpansion
{
    private const char HomeMark = '\uE000';
    private const char DirectoryMark = '\uE001';

    public const char Substituted = '\uE002';

    public const string SubstitutedWord = "\uE002";

    public static IReadOnlyList<string> Words(ShellReader.Command command, string directory) =>
        [.. command.Words.Select((word, i) => Word(command.RawWord(i), command.Source.Posix, directory) ?? word)];

    public static string? Word(string raw, bool posix, string directory)
    {
        var tilde = posix ? PosixTildeRegex() : PowerShellTildeRegex();
        if (!raw.Contains('$') && !raw.Contains('`') && !tilde.IsMatch(raw))
            return null;

        var known = WithSubstitutionsMarked(raw, posix);
        var quoted = ShellReader.Read(known, posix).Source.SingleQuotes;
        var escape = posix ? '\\' : '`';
        var passed = 0;
        var marked = VariableRegex().Replace(known, variable =>
            IsIn(quoted, variable.Index, ref passed) || IsEscaped(known, variable.Index, escape) || (posix && variable.Value.Any(char.IsAsciiLetterLower))
                ? variable.Value
                : MarkOf(variable.Value).ToString());
        marked = tilde.Replace(marked, HomeMark.ToString());
        if (marked == raw || ShellReader.Read(marked, posix).Commands is not [{ Words: [var word] }])
            return null;
        return word.Replace(HomeMark.ToString(), Home(posix), StringComparison.Ordinal)
            .Replace(DirectoryMark.ToString(), directory, StringComparison.Ordinal);
    }

    private static bool IsIn(List<Range> ranges, int at, ref int passed)
    {
        while (passed < ranges.Count && ranges[passed].End.Value <= at)
            passed++;
        return passed < ranges.Count && ranges[passed].Start.Value <= at;
    }

    private static string WithSubstitutionsMarked(string raw, bool posix)
    {
        var marked = new StringBuilder();
        var from = 0;
        foreach (var execution in ShellReader.Read(raw, posix).Source.Executions.Where(e => e.Kind != ShellReader.ExecutionKind.Group))
        {
            marked.Append(raw, from, execution.Token.Start.Value - from).Append(Substituted);
            from = execution.Token.End.Value;
        }
        return marked.Append(raw, from, raw.Length - from).ToString();
    }

    private static char MarkOf(string variable) => variable.Contains("HOME", StringComparison.OrdinalIgnoreCase) ? HomeMark : DirectoryMark;

    private static bool IsEscaped(string text, int at, char escape)
    {
        var first = at;
        while (first > 0 && text[first - 1] == escape)
            first--;
        return (at - first) % 2 == 1;
    }

    private static string Home(bool posix) =>
        posix && Environment.GetEnvironmentVariable("HOME") is { Length: > 0 } home
            ? home
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);

    [GeneratedRegex(@"^~(?=(?:\\\n)*(?:/|\z))")]
    private static partial Regex PosixTildeRegex();

    [GeneratedRegex(@"^~(?=[/\\]|\z)")]
    private static partial Regex PowerShellTildeRegex();

    [GeneratedRegex(@"\$(?:(?:HOME|PWD)(?![A-Za-z0-9_])|\{(?:HOME|PWD)\})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VariableRegex();
}
