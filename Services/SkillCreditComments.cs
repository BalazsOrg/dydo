namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The credit comments a skill must not carry (DYD-1852): credits live in <c>third-party-notices/</c>.
/// A credit comment is an HTML comment, wrapped across lines or not, whose text names a license in
/// parentheses (one of a closed list of SPDX ids: <c>(MIT)</c>, <c>(Apache-2.0)</c>, ...), opens with
/// <c>Credit:</c> or <c>Credits:</c>, or says a passage was adapted, adopted, ported, vendored or
/// borrowed, with at most two words before <c>from</c> (<c>Adapted from</c>, <c>Adopted unchanged
/// from</c>). A comment is known by its text: whitespace runs collapsed, its delimiters and the space
/// beside them dropped. The one definition of a credit: the repository test <c>SkillTreeCreditTests</c>
/// reads skill files with it, and the guard's post-write nudge reads a landed skill file with it (DYD-1885).
/// </summary>
internal static partial class SkillCreditComments
{
    /// <summary>The credit comments in a text, each with the line it starts on and its text.</summary>
    public static List<(int Line, string Credit)> Find(string text)
    {
        var found = new List<(int, string)>();
        foreach (Match comment in CommentRegex().Matches(text))
        {
            var inner = WhitespaceRegex().Replace(comment.Groups[1].Value, " ").Trim();
            if (CreditRegex().IsMatch(inner))
                found.Add((text.AsSpan(0, comment.Index).Count('\n') + 1, inner));
        }
        return found;
    }

    /// <summary>A comment as a warning shows it.</summary>
    public static string Shown(string credit) => $"<!-- {credit} -->";

    /// <summary>
    /// A file's text: decoded by its byte-order mark; as UTF-8 when it holds no NUL; otherwise as
    /// UTF-16 without a mark. The byte order tried first is the one the NULs point to: ASCII text
    /// puts its NUL in the high byte, the second of each pair in little-endian and the first in
    /// big-endian. A decoding counts only when it is text (every character printable, a tab or a line
    /// end, and no lone surrogate). Null when neither order is, which is no text.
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
        var highFirst = Enumerable.Range(0, bytes.Length).Count(i => bytes[i] == 0 && i % 2 == 0);
        var highSecond = Enumerable.Range(0, bytes.Length).Count(i => bytes[i] == 0 && i % 2 == 1);
        var bigEndianFirst = highFirst > highSecond;
        return new[] { Strict(bigEndianFirst), Strict(!bigEndianFirst) }
            .Select(encoding => TryDecode(encoding, bytes))
            .FirstOrDefault(text => text != null && text.All(c => c is '\t' or '\n' or '\r' || !char.IsControl(c)));
    }

    private static UnicodeEncoding Strict(bool bigEndian) => new(bigEndian, byteOrderMark: false, throwOnInvalidBytes: true);

    private static string? TryDecode(Encoding encoding, byte[] bytes)
    {
        try { return encoding.GetString(bytes); }
        catch (DecoderFallbackException) { return null; }
    }

    [GeneratedRegex(@"<!--([\s\S]*?)-->")]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    // A licence in parentheses, the whole parenthesis one of these SPDX identifiers (a closed list:
    // an id with an invented suffix is no licence); an opening Credit: or Credits:; or an attribution
    // verb with at most two words, and any punctuation, before "from".
    [GeneratedRegex(@"\(\s*(?:MIT|MIT-0|ISC|Zlib|Unlicense|0BSD|WTFPL|BSL-1\.0|PSF-2\.0|Python-2\.0|PostgreSQL|X11|Artistic-[12]\.0|OFL-1\.1"
        + @"|CC0(?:-1\.0)?|CC-BY(?:-SA|-ND|-NC|-NC-SA|-NC-ND)?-(?:1\.0|2\.0|2\.5|3\.0|4\.0)"
        + @"|Apache|Apache-(?:1\.0|1\.1|2\.0)|Apache 2\.0|Apache License 2\.0"
        + @"|BSD|BSD-1-Clause|BSD-2-Clause|BSD-2-Clause-Patent|BSD-3-Clause|BSD-3-Clause-Clear|BSD-4-Clause"
        + @"|MPL|MPL-(?:1\.0|1\.1|2\.0)|EPL|EPL-(?:1\.0|2\.0)"
        + @"|GPL|GPL-(?:2\.0|3\.0)(?:-only|-or-later|\+)?|LGPL|LGPL-(?:2\.0|2\.1|3\.0)(?:-only|-or-later|\+)?|AGPL|AGPL-3\.0(?:-only|-or-later)?)\s*\)"
        + @"|^credits?\s*:"
        + @"|\b(?:adapted|adopted|ported|vendored|borrowed)\b(?:\W+[\w'-]+){0,2}?\W+from\b", RegexOptions.IgnoreCase)]
    private static partial Regex CreditRegex();
}
