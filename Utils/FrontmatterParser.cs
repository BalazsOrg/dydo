namespace DynaDocs.Utils;

/// <summary>
/// Shared YAML frontmatter extraction: the single parsing path for every frontmatter reader.
/// </summary>
public static class FrontmatterParser
{
    /// <summary>
    /// Returns null if the content has no valid frontmatter block.
    /// Keys are returned as-is (not lowercased) - callers handle casing.
    /// </summary>
    public static Dictionary<string, string>? ParseFields(string content)
    {
        var yaml = ExtractYamlBlock(content);
        if (yaml == null) return null;

        var fields = new Dictionary<string, string>();

        foreach (var line in yaml.Split('\n'))
        {
            var colonIndex = line.IndexOf(':');
            if (colonIndex < 0) continue;

            var key = line[..colonIndex].Trim();
            if (key.Length == 0) continue;

            var value = Scalar(line[(colonIndex + 1)..]);
            fields.TryAdd(key, value);
        }

        return fields;
    }

    /// <summary>
    /// Returns the original content unchanged if no frontmatter is present.
    /// </summary>
    public static string StripFrontmatter(string content)
    {
        var bounds = Bounds(content);
        return bounds == null ? content : content[bounds.Value.BodyStart..].TrimStart();
    }

    internal static string Scalar(string raw)
    {
        var value = WithoutComment(raw).Trim();
        return value.Length > 1 && value[0] is '\'' or '"' && value[^1] == value[0] ? value[1..^1] : value;
    }

    internal static string WithoutComment(string value)
    {
        char quote = '\0';
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (quote != '\0')
            {
                if (c == '\\' && quote == '"') i++;
                else if (c == quote) quote = '\0';
            }
            else if (c is '\'' or '"') quote = c;
            else if (c == '#' && (i == 0 || char.IsWhiteSpace(value[i - 1]))) return value[..i];
        }
        return value;
    }

    internal static string? ExtractYamlBlock(string content)
    {
        var bounds = Bounds(content);
        return bounds == null ? null : content[bounds.Value.YamlStart..bounds.Value.CloserStart];
    }

    public static string UpsertField(string content, string key, string value)
    {
        var bounds = Bounds(content);
        if (bounds == null) return content;

        var openerLen = bounds.Value.YamlStart - 1;
        var closerStart = bounds.Value.CloserStart;
        var lines = content[openerLen..closerStart].Split('\n').ToList();
        SetKeyLine(lines, key, value);
        return content[..openerLen] + string.Join('\n', lines) + content[closerStart..];
    }

    private static void SetKeyLine(List<string> lines, string key, string value)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var colon = lines[i].IndexOf(':');
            if (colon < 0 || !lines[i][..colon].Trim().Equals(key, StringComparison.Ordinal))
                continue;
            lines[i] = $"{key}: {value}";
            return;
        }

        var insertAt = lines.Count;
        while (insertAt > 1 && lines[insertAt - 1].Trim().Length == 0)
            insertAt--;
        lines.Insert(insertAt, $"{key}: {value}");
    }

    internal static (int YamlStart, int CloserStart, int BodyStart)? Bounds(string content)
    {
        var openerNewline = content.IndexOf('\n');
        if (openerNewline < 0) return null;
        if (!IsDelimiterLine(content, 0, openerNewline)) return null;

        var lineStart = openerNewline + 1;
        while (true)
        {
            var newline = content.IndexOf('\n', lineStart);
            var lineEnd = newline < 0 ? content.Length : newline;
            if (IsDelimiterLine(content, lineStart, lineEnd))
                return (openerNewline + 1, lineStart, newline < 0 ? content.Length : newline + 1);
            if (newline < 0) return null;
            lineStart = newline + 1;
        }
    }

    private static bool IsDelimiterLine(string content, int start, int end)
    {
        while (end > start && char.IsWhiteSpace(content[end - 1]))
            end--;
        return content.AsSpan(start, end - start).SequenceEqual("---");
    }
}
