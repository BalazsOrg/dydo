namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal static partial class SkillComments
{
    public readonly record struct Comment(int Line, string Text, bool IsCredit);

    private const int ShownLength = 160;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePreciseSourceLocation().Build();

    public static List<Comment> Find(string text, string path)
    {
        var visible = IsMarkdown(path) ? CodeBlanked(text) : text;
        var found = new List<Comment>();
        var line = 1;
        var counted = 0;
        var at = visible.IndexOf("<!--", StringComparison.Ordinal);
        while (at >= 0)
        {
            var close = visible.IndexOf("-->", at + 4, StringComparison.Ordinal);
            var end = close < 0 ? visible.Length : close;
            line += LineBreaks(text.AsSpan(counted, at - counted));
            counted = at;
            var inner = WhitespaceRegex().Replace(text[(at + 4)..end], " ").Trim();
            found.Add(new Comment(line, inner, CreditRegex().IsMatch(inner)));
            at = close < 0 ? -1 : visible.IndexOf("<!--", close + 3, StringComparison.Ordinal);
        }
        return found;
    }

    public static string Shown(string text)
    {
        if (text.Length > ShownLength)
            return $"<!-- {text[..ShownLength]} … -->";
        return text.Length == 0 ? "<!-- -->" : $"<!-- {text} -->";
    }

    private static bool IsMarkdown(string path) =>
        path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase);

    private static string CodeBlanked(string text)
    {
        var chars = text.ToCharArray();
        foreach (var code in Markdown.Parse(text, Pipeline).Descendants().Where(node => node is CodeBlock or CodeInline))
        {
            Blank(chars, code.Span.Start, code.Span.End);
            if (code is CodeBlock block)
                foreach (var line in block.Lines.Lines.Take(block.Lines.Count))
                    Blank(chars, line.Slice.Start, line.Slice.End);
        }
        return new string(chars);
    }

    private static void Blank(char[] chars, int from, int to)
    {
        for (var i = Math.Max(from, 0); i <= Math.Min(to, chars.Length - 1); i++)
            if (chars[i] is not ('\n' or '\r'))
                chars[i] = ' ';
    }

    private static int LineBreaks(ReadOnlySpan<char> text)
    {
        var breaks = 0;
        for (var i = 0; i < text.Length; i++)
            if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n')))
                breaks++;
        return breaks;
    }

    public static string? Decode(byte[] bytes)
    {
        using (var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true))
        {
            var text = reader.ReadToEnd();
            if (reader.CurrentEncoding is not UTF8Encoding || !bytes.Contains((byte)0))
                return text;
        }
        if (bytes.Length % 2 != 0)
            return null;
        var highFirst = 0;
        var highSecond = 0;
        for (var i = 0; i < bytes.Length; i++)
            if (bytes[i] == 0)
                _ = i % 2 == 0 ? highFirst++ : highSecond++;
        var bigEndianFirst = highFirst > highSecond;
        return new[] { Strict(bigEndianFirst), Strict(!bigEndianFirst) }
            .Select(encoding => TryDecode(encoding, bytes))
            .Where(text => text != null && text.All(c => c is '\t' or '\n' or '\r' || !char.IsControl(c)))
            .OrderByDescending(text => text!.Count(c => c is ' ' or '\t' or '\n' or '\r'))
            .FirstOrDefault();
    }

    private static UnicodeEncoding Strict(bool bigEndian) => new(bigEndian, byteOrderMark: false, throwOnInvalidBytes: true);

    private static string? TryDecode(Encoding encoding, byte[] bytes)
    {
        try { return encoding.GetString(bytes); }
        catch (DecoderFallbackException) { return null; }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\(\s*(?:MIT|MIT-0|ISC|Zlib|Unlicense|0BSD|WTFPL|BSL-1\.0|PSF-2\.0|Python-2\.0|PostgreSQL|X11|Artistic-[12]\.0|OFL-1\.1"
        + @"|CC0(?:-1\.0)?|CC-BY(?:-SA|-ND|-NC|-NC-SA|-NC-ND)?-(?:1\.0|2\.0|2\.5|3\.0|4\.0)"
        + @"|Apache|Apache-(?:1\.0|1\.1|2\.0)|Apache 2\.0|Apache License 2\.0"
        + @"|BSD|BSD-1-Clause|BSD-2-Clause|BSD-2-Clause-Patent|BSD-3-Clause|BSD-3-Clause-Clear|BSD-4-Clause"
        + @"|MPL|MPL-(?:1\.0|1\.1|2\.0)|EPL|EPL-(?:1\.0|2\.0)"
        + @"|GPL|GPL-(?:2\.0|3\.0)(?:-only|-or-later|\+)?|LGPL|LGPL-(?:2\.0|2\.1|3\.0)(?:-only|-or-later|\+)?|AGPL|AGPL-3\.0(?:-only|-or-later)?)\s*\)"
        + @"|^credits?\s*:"
        + @"|(?<![\p{L}\p{N}])(?:adapted|adopted|ported|vendored|borrowed)(?![\p{L}\p{N}])(?:[\W_]+[\p{L}\p{N}'-]+){0,2}?[\W_]+from(?![\p{L}\p{N}])", RegexOptions.IgnoreCase)]
    private static partial Regex CreditRegex();
}
