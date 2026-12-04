namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The comments a skill file must not carry (DYD-1909): no HTML comment belongs in a skill, because it
/// pollutes the file when an agent reads it for its purpose. A comment is an HTML comment, wrapped
/// across lines or not; one opened and never closed runs to the end of the file. In a Markdown file a
/// comment shown inside fenced code or an inline code span is an example, not a comment. A comment is
/// known by its text: whitespace runs collapsed, its delimiters and the space beside them dropped.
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

    /// <summary>
    /// The comments in the text of the file at <paramref name="path"/>, in order. One pass: each
    /// opener is closed by the first closer after it, and the line count carries on from the last
    /// comment found.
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
            line += visible.AsSpan(counted, at - counted).Count('\n');
            counted = at;
            var inner = WhitespaceRegex().Replace(visible[(at + 4)..end], " ").Trim();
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
    /// The Markdown text with its fenced code blocks and inline code spans blanked: every character
    /// in them but a line feed becomes a space, so offsets and line numbers stay as they were. A fence
    /// is three or more backticks or tildes, indented at most three spaces; it closes at a line of the
    /// same character, at least as long, or runs to the end of the file. An inline code span opens at
    /// a run of backticks not escaped by a backslash, and closes at the next run of the same length in
    /// the same paragraph.
    /// </summary>
    private static string CodeBlanked(string text)
    {
        var chars = text.ToCharArray();
        var paragraph = -1;
        var fence = '\0';
        var fenceLength = 0;
        for (var start = 0; start < text.Length;)
        {
            var lineEnd = text.IndexOf('\n', start);
            var next = lineEnd < 0 ? text.Length : lineEnd + 1;
            var line = text.AsSpan(start, next - start).TrimEnd("\r\n");
            if (fence != '\0')
            {
                if (Fence(line, closing: true) is { } closer && closer.Char == fence && closer.Length >= fenceLength)
                    fence = '\0';
                Blank(chars, start, next);
            }
            else if (Fence(line, closing: false) is { } opener)
            {
                BlankSpans(chars, paragraph, start);
                paragraph = -1;
                (fence, fenceLength) = opener;
                Blank(chars, start, next);
            }
            else if (line.IsWhiteSpace())
            {
                BlankSpans(chars, paragraph, start);
                paragraph = -1;
            }
            else if (paragraph < 0)
                paragraph = start;
            start = next;
        }
        BlankSpans(chars, paragraph, text.Length);
        return new string(chars);
    }

    // The fence a line opens or closes: its character and length; null when it is no fence. An
    // opening backtick fence's info string holds no backtick; a closing fence has nothing after it.
    private static (char Char, int Length)? Fence(ReadOnlySpan<char> line, bool closing)
    {
        var indent = line.Length - line.TrimStart(' ').Length;
        if (indent > 3 || indent == line.Length || line[indent] is not ('`' or '~'))
            return null;
        var mark = line[indent];
        var rest = line[indent..];
        var length = rest.Length - rest.TrimStart(mark).Length;
        var after = rest[length..];
        if (length < 3 || (closing ? !after.IsWhiteSpace() : mark == '`' && after.Contains('`')))
            return null;
        return (mark, length);
    }

    // Blanks each inline code span in chars[from..to), a paragraph; nothing when from is negative.
    // Each run of backticks is visited once: a closer is found by its length, from the runs left.
    private static void BlankSpans(char[] chars, int from, int to)
    {
        if (from < 0)
            return;
        var runs = new List<(int At, int Length, bool Escaped)>();
        for (var i = from; i < to;)
        {
            if (chars[i] != '`') { i++; continue; }
            var length = 1;
            while (i + length < to && chars[i + length] == '`')
                length++;
            runs.Add((i, length, Escaped(chars, from, i)));
            i += length;
        }
        var byLength = runs.Select((run, index) => (run, index))
            .GroupBy(r => r.run.Length)
            .ToDictionary(g => g.Key, g => new Queue<int>(g.Select(r => r.index)));
        var done = -1;
        for (var k = 0; k < runs.Count; k++)
        {
            if (k <= done || runs[k].Escaped)
                continue;
            var later = byLength[runs[k].Length];
            while (later.Count > 0 && later.Peek() <= k)
                later.Dequeue();
            if (later.Count == 0)
                continue;
            var closer = later.Dequeue();
            Blank(chars, runs[k].At, runs[closer].At + runs[closer].Length);
            done = closer;
        }
    }

    // Whether the character at i follows an odd run of backslashes inside chars[from..].
    private static bool Escaped(char[] chars, int from, int i)
    {
        var slashes = 0;
        while (i - slashes - 1 >= from && chars[i - slashes - 1] == '\\')
            slashes++;
        return slashes % 2 == 1;
    }

    private static void Blank(char[] chars, int from, int to)
    {
        for (var i = from; i < to; i++)
            if (chars[i] != '\n')
                chars[i] = ' ';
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
