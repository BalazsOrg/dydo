namespace DynaDocs.Services;

using System.Text;

/// <summary>A command split into its commands and words.</summary>
public partial class BashCommandAnalyzer
{
    // QUIRK(PowerShell 7.6.9): a bare carriage return separates commands, where bash reads it as word text.
    private static int CheckCommandSeparator(string command, int i, bool posix)
    {
        var c = command[i];
        if (c == ';' || c == '\n' || (!posix && c == '\r' && (i + 1 == command.Length || command[i + 1] != '\n')))
            return 1;
        if (c == '&' && i + 1 < command.Length && command[i + 1] == '&')
            return 2;
        if (c == '|' && i + 1 < command.Length && command[i + 1] == '|')
            return 2;
        if (c == '|')
            return i > 0 && command[i - 1] == '>' && !IsEscaped(command, i - 1) ? 0 : 1;
        return 0;
    }

    private static bool IsEscaped(string command, int i)
    {
        if (i == 0 || command[i - 1] is not ('\\' or '`'))
            return false;
        var start = i - 1;
        while (start > 0 && command[start - 1] == command[i - 1])
            start--;
        return (i - start) % 2 == 1;
    }

    private static bool AppendQuote(char c, StringBuilder current,
        ref bool inSingleQuote, ref bool inDoubleQuote)
    {
        if (c == '\'' && !inDoubleQuote)
            inSingleQuote = !inSingleQuote;
        else if (c == '"' && !inSingleQuote)
            inDoubleQuote = !inDoubleQuote;
        else
            return false;

        current.Append(c);
        return true;
    }

    private static int ConsumeUnquoted(string command, int i, StringBuilder current,
        List<string> parts, bool dropComments, bool posix)
    {
        if (dropComments && command[i] == '#' && (current.Length == 0 || char.IsWhiteSpace(current[^1])))
        {
            var newline = command.IndexOf('\n', i);
            return (newline < 0 ? command.Length : newline) - i;
        }

        var sepLen = CheckCommandSeparator(command, i, posix);
        if (sepLen > 0 && current.Length > 0)
        {
            parts.Add(current.ToString());
            current.Clear();
        }
        return sepLen;
    }

    internal static IEnumerable<string> SplitCommand(string command, bool dropComments = false)
    {
        var pwsh = SplitCommand(command, dropComments, posix: false);
        var pwshParts = new HashSet<string>(pwsh, StringComparer.Ordinal);
        return pwsh.Concat(SplitCommand(command, dropComments, posix: true).Where(part => !pwshParts.Contains(part)));
    }

    private static List<string> SplitCommand(string command, bool dropComments, bool posix)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var inSingleQuote = false;
        var inDoubleQuote = false;
        var escapeNext = false;

        for (int i = 0; i < command.Length; i++)
        {
            var c = command[i];

            if (escapeNext)
            {
                current.Append(c);
                escapeNext = false;
                continue;
            }

            if (c == '\\' && !inSingleQuote)
            {
                escapeNext = true;
                current.Append(c);
                continue;
            }

            if (AppendQuote(c, current, ref inSingleQuote, ref inDoubleQuote))
                continue;

            if (!inSingleQuote && !inDoubleQuote)
            {
                var consumed = ConsumeUnquoted(command, i, current, parts, dropComments, posix);
                if (consumed > 0)
                {
                    i += consumed - 1;
                    continue;
                }
            }

            current.Append(c);
        }

        if (current.Length > 0)
            parts.Add(current.ToString());

        return parts;
    }

    private static List<string> TokenizeCommand(string command)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        var inSingleQuote = false;
        var inDoubleQuote = false;
        var escapeNext = false;

        foreach (var c in command)
        {
            if (escapeNext)
            {
                current.Append(c);
                escapeNext = false;
                continue;
            }

            if (c == '\\' && !inSingleQuote)
            {
                escapeNext = true;
                continue;
            }

            if (c == '\'' && !inDoubleQuote)
            {
                inSingleQuote = !inSingleQuote;
                continue;
            }

            if (c == '"' && !inSingleQuote)
            {
                inDoubleQuote = !inDoubleQuote;
                continue;
            }

            if (char.IsWhiteSpace(c) && !inSingleQuote && !inDoubleQuote)
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0)
            tokens.Add(current.ToString());

        return tokens;
    }

    private static IEnumerable<string> ExtractPaths(IEnumerable<string> tokens)
    {
        return tokens
            .Where(t => !t.StartsWith("-") && !string.IsNullOrEmpty(t))
            .Where(t => !IsShellOperator(t))
            .Where(LooksLikePath);
    }
}
