namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// A command's words with the home and the current folder filled in as its shell fills them (DYD-4265): an unquoted
/// <c>~</c> that opens a word, alone or before a slash, and <c>$HOME</c>, <c>${HOME}</c>, <c>$PWD</c> and
/// <c>${PWD}</c> outside single quotes and unescaped, their names in any case in PowerShell. Any other variable and a <c>~user</c> stay as written.
/// <see cref="ShellReader"/> still reads the quotes: each place that expands is marked in the word as written, the
/// marked word is read, and the marks give way to the folders. A substitution keeps its mark, <see cref="Substituted"/>:
/// what it prints is unknown, so a folder that holds one names none, and the rest of a command string still counts (DYD-4313).
/// </summary>
internal static partial class PlainExpansion
{
    // Private-use characters, which no folder a command names holds.
    private const char HomeMark = '\uE000';
    private const char DirectoryMark = '\uE001';

    /// <summary>What stands in a filled-in word for a substitution's output.</summary>
    public const char Substituted = '\uE002';

    /// <summary>The word a substitution makes when it stands alone.</summary>
    public const string SubstitutedWord = "\uE002";

    /// <summary><paramref name="command"/>'s words when it runs in <paramref name="directory"/>.</summary>
    public static IReadOnlyList<string> Words(ShellReader.Command command, string directory) =>
        [.. command.Words.Select((word, i) => Word(command.RawWord(i), command.Source.Posix, directory) ?? word)];

    /// <summary>The word written <paramref name="raw"/>, expanded, or null when it holds nothing to expand and no substitution, or is no single word.</summary>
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

    // Whether at lies in one of ranges, which stand in order; passed counts those before every later at (DYD-4490).
    private static bool IsIn(List<Range> ranges, int at, ref int passed)
    {
        while (passed < ranges.Count && ranges[passed].End.Value <= at)
            passed++;
        return passed < ranges.Count && ranges[passed].Start.Value <= at;
    }

    // The reader lists the substitutions in the order they stand, none inside another.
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

    // bash takes its home from HOME, and PowerShell on Windows from the user's profile.
    private static string Home(bool posix) =>
        posix && Environment.GetEnvironmentVariable("HOME") is { Length: > 0 } home
            ? home
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);

    // The slash may stand on the next line, after a continuation (DYD-4342).
    [GeneratedRegex(@"^~(?=(?:\\\n)*(?:/|\z))")]
    private static partial Regex PosixTildeRegex();

    [GeneratedRegex(@"^~(?=[/\\]|\z)")]
    private static partial Regex PowerShellTildeRegex();

    // In any case, as PowerShell takes a variable's name; bash's are the upper-case ones only.
    [GeneratedRegex(@"\$(?:(?:HOME|PWD)(?![A-Za-z0-9_])|\{(?:HOME|PWD)\})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VariableRegex();
}
