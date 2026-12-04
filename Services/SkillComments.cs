namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

/// <summary>
/// The comments a skill file must not carry (DYD-1909): no HTML comment belongs in a skill, because it
/// pollutes the file when an agent reads it for its purpose. A comment is an HTML comment, wrapped
/// across lines or not; one opened and never closed runs to the end of the file. In a Markdown file a
/// comment shown inside a code block (fenced or indented, at any depth) or an inline code span is an
/// example, not a comment; Markdig, the parser dydo reads Markdown with, says where the code is. A
/// comment is known by its text: whitespace runs collapsed, its delimiters and the space beside them
/// dropped.
///
/// A credit comment (DYD-1852) is one whose text names a license in parentheses (one of a closed list
/// of SPDX ids: <c>(MIT)</c>, <c>(Apache-2.0)</c>, ...), opens with <c>Credit:</c> or <c>Credits:</c>,
/// or says a passage was adapted, adopted, ported, vendored or borrowed, with at most two words before
/// <c>from</c> (<c>Adapted from</c>, <c>Adopted unchanged from</c>); a credit belongs in
/// <c>third-party-notices/</c>. The one definition of both: the repository test
/// <c>SkillTreeCommentTests</c> reads skill files with it, and the guard's post-write nudge reads a
/// landed skill file with it (DYD-1885).
/// </summary>
internal static partial class SkillComments
{
    /// <summary>A comment: the line it starts on, its text, and whether it is a credit.</summary>
    public readonly record struct Comment(int Line, string Text, bool IsCredit);

    // A comment longer than this is cut where a notice shows it.
    private const int ShownLength = 160;

    // Source spans for every block and inline, so code can be found in the text it came from.
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePreciseSourceLocation().Build();

    /// <summary>
    /// The comments in the text of the file at <paramref name="path"/>, in order. One pass: each
    /// opener outside code is closed by the first closer after it, and the line count carries on from
    /// the last comment found. A line ends at a line feed, a carriage return, or both.
    /// </summary>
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

    /// <summary>A comment as a notice shows it, cut when it is long.</summary>
    public static string Shown(string text)
    {
        if (text.Length > ShownLength)
            return $"<!-- {text[..ShownLength]} … -->";
        return text.Length == 0 ? "<!-- -->" : $"<!-- {text} -->";
    }

    private static bool IsMarkdown(string path) =>
        path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The Markdown text with every code block and inline code span blanked, as Markdig parses it:
    /// each character in them but a line end becomes a space, so offsets and line numbers stay as they
    /// were. Raw HTML stays as written, so a comment in an HTML block, a block quote or a list is
    /// still seen, and a fence written inside an HTML block is no fence.
    /// </summary>
    private static string CodeBlanked(string text)
    {
        var chars = text.ToCharArray();
        foreach (var code in Markdown.Parse(text, Pipeline).Descendants().Where(node => node is CodeBlock or CodeInline))
        {
            Blank(chars, code.Span.Start, code.Span.End);
            // A block's span can stop short of a last line with no line end; its lines are exact.
            if (code is CodeBlock block)
                foreach (var line in block.Lines.Lines.Take(block.Lines.Count))
                    Blank(chars, line.Slice.Start, line.Slice.End);
        }
        return new string(chars);
    }

    // Blanks chars[from..to], both ends inclusive and clamped to the text, keeping line ends.
    private static void Blank(char[] chars, int from, int to)
    {
        for (var i = Math.Max(from, 0); i <= Math.Min(to, chars.Length - 1); i++)
            if (chars[i] is not ('\n' or '\r'))
                chars[i] = ' ';
    }

    // The line breaks in a run of text: a line feed, a carriage return, or the two together.
    private static int LineBreaks(ReadOnlySpan<char> text)
    {
        var breaks = 0;
        for (var i = 0; i < text.Length; i++)
            if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n')))
                breaks++;
        return breaks;
    }

    /// <summary>
    /// A file's text: decoded by its byte-order mark; as UTF-8 when it holds no NUL; otherwise as
    /// UTF-16 without a mark. A decoding counts only when it is text (every character printable, a tab
    /// or a line end, and no lone surrogate). Of the two byte orders, the one that reads more spaces,
    /// tabs and line ends wins, since the other order turns them into rare characters; on a tie, the
    /// one the NULs point to: ASCII text puts its NUL in the high byte, the second of each pair in
    /// little-endian and the first in big-endian. Null when neither order is text.
    /// </summary>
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

    // A licence in parentheses, the whole parenthesis one of these SPDX identifiers (a closed list:
    // an id with an invented suffix is no licence); an opening Credit: or Credits:; or an attribution
    // verb with at most two words, and any punctuation or underscores, before "from".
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
