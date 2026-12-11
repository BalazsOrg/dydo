using System;
using System.Collections.Generic;
using System.Linq;

namespace Dydo.Analyzers;

internal static class CommentForms
{
    private const string TodoOpening = "TODO(";

    private const string TodoKey = "remove-when:";

    private const string QuirkOpening = "QUIRK(";

    internal static bool IsTodoOrQuirk(IEnumerable<string> lines)
    {
        var text = lines.Where(line => line.Length > 0).ToList();
        return text.Count == 1 && (IsTodo(text[0]) || IsQuirk(text[0]));
    }

    private static bool IsTodo(string line)
    {
        if (!line.StartsWith(TodoOpening, StringComparison.Ordinal) || Closing(line, TodoOpening.Length - 1) != line.Length - 1)
        {
            return false;
        }

        var inside = line.Substring(TodoOpening.Length, line.Length - 1 - TodoOpening.Length);
        return inside.StartsWith(TodoKey, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(inside.Substring(TodoKey.Length));
    }

    private static bool IsQuirk(string line)
    {
        if (!line.StartsWith(QuirkOpening, StringComparison.Ordinal))
        {
            return false;
        }

        var close = Closing(line, QuirkOpening.Length - 1);
        return close > 0
            && close + 1 < line.Length
            && line[close + 1] == ':'
            && !string.IsNullOrWhiteSpace(line.Substring(QuirkOpening.Length, close - QuirkOpening.Length))
            && !string.IsNullOrWhiteSpace(line.Substring(close + 2));
    }

    private static int Closing(string text, int open)
    {
        var depth = 0;
        for (var index = open; index < text.Length; index++)
        {
            if (text[index] == '(')
            {
                depth++;
            }
            else if (text[index] == ')' && --depth == 0)
            {
                return index;
            }
        }

        return -1;
    }
}
