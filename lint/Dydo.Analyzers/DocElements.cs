using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Dydo.Analyzers;

internal sealed class DocElements
{
    private static readonly Regex Tag = new(
        @"<(/?)([:A-Z_a-zÀ-ÖØ-öø-˿Ͱ-ͽͿ-῿‌‍⁰-↏Ⰰ-⿯"
            + @"、-퟿豈-﷏ﷰ-�\uD800-\uDB7F][^\s/<>=]*)[^<>]*?(/?)>",
        RegexOptions.CultureInvariant);

    private static readonly Regex Unparsed = new(@"<!\[CDATA\[.*?\]\]>|<!--.*?-->|<\?.*?\?>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private readonly List<DocElement> found = new();

    private readonly Stack<string> open = new();

    private List<string> nested = new();

    private Match? start;

    internal static IReadOnlyList<DocElement> TopLevel(string body)
    {
        var reader = new DocElements();
        var markup = Unparsed.Replace(body, section => section.Value.Replace('<', '_').Replace('>', '_'));
        foreach (Match tag in Tag.Matches(markup))
        {
            reader.Take(tag);
        }

        if (reader.open.Count > 0)
        {
            reader.Add(body.Length, body.Length);
        }

        return reader.found;
    }

    private static int EndOf(Match tag) => tag.Index + tag.Length;

    private void Take(Match tag)
    {
        var name = tag.Groups[2].Value;
        var closing = tag.Groups[1].Length > 0;
        var selfClosing = tag.Groups[3].Length > 0;
        if (open.Count == 0)
        {
            TakeTopLevel(tag, name, closing, selfClosing);
        }
        else if (closing)
        {
            Close(tag, name);
        }
        else
        {
            nested.Add(name);
            if (!selfClosing)
            {
                open.Push(name);
            }
        }
    }

    private void TakeTopLevel(Match tag, string name, bool closing, bool selfClosing)
    {
        if (closing)
        {
            return;
        }

        if (selfClosing)
        {
            found.Add(new DocElement(name, tag.Index, EndOf(tag), EndOf(tag), EndOf(tag), new List<string>()));
            return;
        }

        start = tag;
        nested = new List<string>();
        open.Push(name);
    }

    private void Close(Match tag, string name)
    {
        if (!open.Contains(name))
        {
            return;
        }

        while (open.Pop() != name)
        {
        }

        if (open.Count == 0)
        {
            Add(tag.Index, EndOf(tag));
        }
    }

    private void Add(int innerEnd, int end)
    {
        var opening = start!;
        found.Add(new DocElement(opening.Groups[2].Value, opening.Index, EndOf(opening), innerEnd, end, nested));
    }
}
