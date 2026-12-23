namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using DynaDocs.Utils;

internal sealed partial record DecisionCitation(int Line, string Field, string? Slug)
{
    private const int LinesBeforeFields = 2;

    public static IEnumerable<DecisionCitation> Read(string content)
    {
        var yaml = FrontmatterParser.ExtractYamlBlock(content)?.ReplaceLineEndings("\n") ?? "";
        var seen = new HashSet<string>();
        foreach (Match field in Fields().Matches(yaml))
        {
            var name = field.Groups["name"].Value;
            var line = yaml.AsSpan(0, field.Index).Count('\n') + LinesBeforeFields;
            var entries = seen.Add(name) ? Entries(field.Groups["value"].Value) : [(0, null)];
            foreach (var (offset, text) in entries)
                foreach (var (role, slug) in Slugs(name, text))
                    yield return new(line + offset, role, slug);
        }
    }

    private static IEnumerable<(int Offset, string? Text)> Entries(string value)
    {
        if (value.TrimStart().StartsWith('[')) return FlowEntries(value);
        if (value.IndexOf('\n') is var newline and >= 0 && WithoutComment(value[..newline]).Length == 0)
            return BlockEntries(value);
        return WithoutComment(value) is { Length: > 0 } scalar ? [(0, scalar)] : [];
    }

    private static IEnumerable<(int Offset, string? Text)> FlowEntries(string value)
    {
        var list = FlowList().Match(value);
        if (!list.Success) return [(0, null)];
        return list.Groups["entry"].Captures
            .Select(entry => (value.AsSpan(0, entry.Index).Count('\n'), (string?)entry.Value.Trim()));
    }

    private static List<(int Offset, string? Text)> BlockEntries(string value)
    {
        var lines = value.Split('\n');
        var entries = new List<(int Offset, string? Text)>();
        var indent = -1;
        for (var i = 1; i < lines.Length; i++)
        {
            var text = lines[i].TrimStart();
            if (text.Length == 0 || text.StartsWith('#')) continue;
            var depth = lines[i].Length - text.Length;
            if (indent < 0) indent = depth;
            if (depth == indent && text.StartsWith("- ", StringComparison.Ordinal))
                entries.Add((i, text[2..].Trim()));
            else if (depth > indent && entries.Count > 0)
                entries[^1] = (entries[^1].Offset, entries[^1].Text is { } start ? start + " " + text.TrimEnd() : null);
            else
                entries.Add((i, null));
        }
        return entries;
    }

    private static IEnumerable<(string Role, string? Slug)> Slugs(string field, string? entry)
    {
        var text = Unquoted(entry ?? "");
        if (field == "applies")
        {
            if (text == "new-ground") return [];
            return [(field, Token().IsMatch(text) ? text : null)];
        }
        var pair = Weighed().Match(text);
        return pair.Success
            ? [("weighed winner", pair.Groups["winner"].Value), ("weighed loser", pair.Groups["loser"].Value)]
            : [(field, null)];
    }

    private static string Unquoted(string entry) =>
        entry.StartsWith('\'') || entry.StartsWith('"') ? Quoted().Match(entry).Groups["text"].Value : WithoutComment(entry);

    private static string WithoutComment(string text) => Comment().Replace(text, "").Trim();

    [GeneratedRegex(@"^(?<name>applies|weighed)[ \t]*:(?<value>.*(?:\n(?:[ \t\-#\]].*)?)*)", RegexOptions.Multiline)]
    private static partial Regex Fields();

    [GeneratedRegex("""\A\s*\[(?:\s*(?<entry>'(?:[^']|'')*'|"(?:[^"\\]|\\.)*"|[^\s,\[\]{}'"#][^,\[\]{}#]*)\s*(?:,|(?=\])))*\s*\]\s*(?:#.*\n\s*)*(?:#.*)?\z""")]
    private static partial Regex FlowList();

    [GeneratedRegex("""\A(?:'(?<text>(?:[^']|'')*)'|"(?<text>(?:[^"\\]|\\.)*)")\s*(?:#.*)?\z""")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"(?:\A|\s)#.*")]
    private static partial Regex Comment();

    [GeneratedRegex(@"\A[\w-]{1,100}\z")]
    private static partial Regex Token();

    [GeneratedRegex(@"\A(?<winner>[\w-]{1,100})\s+over\s+(?<loser>[\w-]{1,100})(?=[\s,]|\z)")]
    private static partial Regex Weighed();
}
