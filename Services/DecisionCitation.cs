namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using DynaDocs.Utils;

internal sealed partial record DecisionCitation(int Line, string Field, string? Slug, bool TimedOut = false, bool Duplicate = false)
{
    private const int MatchTimeoutMs = 1000;
    private const int LinesBeforeFields = 2;
    private const string GapPattern = """(?>(?:\s+|(?<=[\s,\[\]'"])#.*)*)""";

    public static IEnumerable<DecisionCitation> Read(string content)
    {
        var yaml = FrontmatterParser.ExtractYamlBlock(content)?.ReplaceLineEndings("\n") ?? "";
        var seen = new HashSet<string>();
        var lines = new LineCounter(yaml);
        foreach (Match field in Fields().Matches(yaml))
        {
            var name = field.Groups["name"].Value;
            var line = lines.Before(field.Index) + LinesBeforeFields;
            if (!seen.Add(name))
            {
                yield return new(line, name, null, Duplicate: true);
                continue;
            }
            foreach (var citation in ReadField(name, field.Groups["value"].Value, line))
                yield return citation;
        }
    }

    private static List<DecisionCitation> ReadField(string name, string value, int line)
    {
        try
        {
            return [.. from entry in Entries(value)
                       from found in Slugs(name, entry.Text)
                       select new DecisionCitation(line + entry.Offset, found.Role, found.Slug)];
        }
        catch (RegexMatchTimeoutException)
        {
            return [new(line, name, null, TimedOut: true)];
        }
    }

    private static IEnumerable<(int Offset, string? Text)> Entries(string value)
    {
        var start = Gap().Match(value).Length;
        if (start == value.Length) return [];
        if (value[start] == '[') return FlowEntries(value);
        var offset = value.AsSpan(0, start).Count('\n');
        return offset > 0 && IsItem(value.AsSpan(start)) ? BlockEntries(value) : [(offset, Scalar(value[start..]))];
    }

    private static IEnumerable<(int Offset, string? Text)> FlowEntries(string value)
    {
        var list = FlowList().Match(value);
        if (!list.Success) return [(0, null)];
        var lines = new LineCounter(value);
        return list.Groups["entry"].Captures.Select(entry => (lines.Before(entry.Index), Scalar(entry.Value)));
    }

    private static IEnumerable<(int Offset, string? Text)> BlockEntries(string value)
    {
        var lines = value.Split('\n');
        var entries = new List<(int Offset, List<string>? Lines)>();
        var indent = -1;
        for (var i = 1; i < lines.Length; i++)
        {
            var text = lines[i].TrimStart();
            var depth = lines[i].Length - text.Length;
            if (text.Length == 0 || text[0] == '#' && (entries.Count == 0 || depth <= indent)) continue;
            if (indent < 0) indent = depth;
            if (depth == indent && IsItem(text))
                entries.Add((i, [text[1..]]));
            else if (depth > indent && entries.Count > 0)
                entries[^1].Lines?.Add(lines[i]);
            else
                entries.Add((i, null));
        }
        return entries.Select(entry => (entry.Offset, entry.Lines is { } parts ? Scalar(string.Join('\n', parts)) : null));
    }

    private sealed class LineCounter(string text)
    {
        private int _index;
        private int _lines;

        public int Before(int index)
        {
            _lines += text.AsSpan(_index..index).Count('\n');
            _index = index;
            return _lines;
        }
    }

    private static bool IsItem(ReadOnlySpan<char> text) => text[0] == '-' && (text.Length == 1 || char.IsWhiteSpace(text[1]));

    private static string? Scalar(string raw)
    {
        var text = raw[Gap().Match(raw).Length..];
        if (text.StartsWith('\'') || text.StartsWith('"'))
            return Quoted().Match(text) is { Success: true } quoted ? quoted.Groups["text"].Value : null;
        return BlockScalar().Match(text) is { Success: true } block
            ? CommentLine().Replace(block.Groups["text"].Value, "").Trim()
            : Comment().Replace(text, "").Trim();
    }

    private static IEnumerable<(string Role, string? Slug)> Slugs(string field, string? entry)
    {
        var text = entry ?? "";
        if (field == "applies")
        {
            if (text == "new-ground") return [];
            return [(field, Token().IsMatch(text) ? text : null)];
        }
        var pair = Weighed().Match(text);
        return pair.Success && !FurtherPair().IsMatch(text)
            ? [("weighed winner", pair.Groups["winner"].Value), ("weighed loser", pair.Groups["loser"].Value)]
            : [(field, null)];
    }

    [GeneratedRegex(@"^(?<name>applies|weighed)[ \t]*:(?<value>.*(?:\n(?:[ \t\-#\]].*)?)*)", RegexOptions.Multiline | RegexOptions.NonBacktracking)]
    private static partial Regex Fields();

    [GeneratedRegex(@"\A" + GapPattern, RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex Gap();

    [GeneratedRegex(@"\A" + GapPattern + @"\[(?>" + GapPattern +
        """(?<entry>'(?:[^']|'')*'|"(?:[^"\\]|\\.)*"|[^\s,\[\]{}'"#](?>[^,\[\]{}#]*))""" +
        GapPattern + @"(?:,|(?=\])))*" + GapPattern + @"\]" + GapPattern + @"\z", RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex FlowList();

    [GeneratedRegex("""\A(?:'(?<text>(?:[^']|'')*)'|"(?<text>(?:[^"\\]|\\.)*)")""" + GapPattern + @"\z", RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\A[>|][-+\d]{0,2}[ \t]*(?:#.*)?\n(?<text>[\s\S]*)\z", RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex BlockScalar();

    [GeneratedRegex("^#.*", RegexOptions.Multiline, MatchTimeoutMs)]
    private static partial Regex CommentLine();

    [GeneratedRegex(@"(?:\A|\s)#.*", RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex Comment();

    [GeneratedRegex(@"\A[\w-]{1,100}\z", RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex Token();

    [GeneratedRegex(@"\A(?<winner>[\w-]{1,100})\s+over\s+(?<loser>[\w-]{1,100})\s*(?:\z|,\s*because\b\W*\w)", RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex Weighed();

    [GeneratedRegex(@"\n[ \t]*\w+-[\w-]+[ \t]+over[ \t]+\w+-[\w-]+[ \t]*(?:,\s*because\b|\n|\z)", RegexOptions.None, MatchTimeoutMs)]
    private static partial Regex FurtherPair();
}
