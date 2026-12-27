using System;
using System.Collections.Generic;
using System.Linq;

namespace Dydo.Analyzers;

internal static class CommentForms
{
    private const string TodoOpening = "TODO(";

    private const string TodoKey = "remove-when:";

    private const string QuirkOpening = "QUIRK(";

    private const string Quotes = "'\"`";

    private const string StringPrefixes = "rRbBfFuU";

    internal static bool IsTodoOrQuirk(IEnumerable<string> lines, out Violation? banned)
    {
        var text = lines.Where(line => line.Length > 0).ToList();
        banned = null;
        if (text.Count != 1)
        {
            return false;
        }

        var line = text[0];
        if (IsTodo(line))
        {
            banned = ContentBans.Find(line);
            return true;
        }

        if (IsQuirk(line))
        {
            banned = ContentBans.Find(line, QuirkOpening.Length, Closing(line, QuirkOpening.Length - 1));
            return true;
        }

        return false;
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
            else
            {
                index = QuoteEnd(text, index);
            }
        }

        return -1;
    }

    private static int QuoteEnd(string text, int index)
    {
        if (Quotes.IndexOf(text[index]) < 0 || !OpensQuote(text, index))
        {
            return index;
        }

        for (var end = index + 1; end < text.Length; end++)
        {
            if (text[end] == '\\')
            {
                end++;
            }
            else if (text[end] == text[index])
            {
                return end;
            }
        }

        return index;
    }

    private static bool OpensQuote(string text, int index)
    {
        var before = index - 1;
        while (before > index - 3 && StringPrefixes.IndexOf(text[before]) >= 0)
        {
            before--;
        }

        return !char.IsLetterOrDigit(text[before]);
    }
}
