namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>
/// A command's words with the home and the current folder filled in as its shell fills them (DYD-4265): an unquoted
/// <c>~</c> that opens a word, alone or before a slash, and <c>$HOME</c>, <c>${HOME}</c>, <c>$PWD</c> and
/// <c>${PWD}</c> outside single quotes and unescaped, their names in any case in PowerShell. Any other variable, a <c>~user</c> and a substitution stay as
/// written. <see cref="ShellReader"/> still reads the quotes: each place that expands is marked in the word as
/// written, the marked word is read, and the marks give way to the folders.
/// </summary>
internal static partial class PlainExpansion
{
    // Private-use characters, which no folder a command names holds.
    private const char HomeMark = '\uE000';
    private const char DirectoryMark = '\uE001';

    /// <summary><paramref name="command"/>'s words when it runs in <paramref name="directory"/>.</summary>
    public static IReadOnlyList<string> Words(ShellReader.Command command, string directory) =>
        [.. command.Words.Select((word, i) => Word(command.RawWord(i), command.Source.Posix, directory) ?? word)];

    /// <summary>The word written <paramref name="raw"/>, expanded, or null when nothing in it expands, it holds a substitution or it is no single word.</summary>
    public static string? Word(string raw, bool posix, string directory)
    {
        var tilde = posix ? PosixTildeRegex() : PowerShellTildeRegex();
        if (!tilde.IsMatch(raw) && !VariableRegex().IsMatch(raw))
            return null;

        var quoted = ShellReader.Read(raw, posix).Source.SingleQuotes;
        var escape = posix ? '\\' : '`';
        var marked = VariableRegex().Replace(raw, variable =>
            quoted.Any(range => range.Start.Value <= variable.Index && variable.Index < range.End.Value)
            || IsEscaped(raw, variable.Index, escape) || (posix && variable.Value.Any(char.IsAsciiLetterLower))
                ? variable.Value
                : MarkOf(variable.Value).ToString());
        marked = tilde.Replace(marked, HomeMark.ToString());
        // The reader leaves a backtick substitution out of the word, so what is left is not the folder (DYD-4299).
        if (marked == raw || ShellReader.Read(marked, posix) is not { Substitutions.Count: 0, Commands: [{ Words: [var word] }] })
            return null;
        return word.Replace(HomeMark.ToString(), Home(posix), StringComparison.Ordinal)
            .Replace(DirectoryMark.ToString(), directory, StringComparison.Ordinal);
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

    [GeneratedRegex(@"^~(?=/|\z)")]
    private static partial Regex PosixTildeRegex();

    [GeneratedRegex(@"^~(?=[/\\]|\z)")]
    private static partial Regex PowerShellTildeRegex();

    // In any case, as PowerShell takes a variable's name; bash's are the upper-case ones only.
    [GeneratedRegex(@"\$(?:(?:HOME|PWD)(?![A-Za-z0-9_])|\{(?:HOME|PWD)\})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VariableRegex();
}
