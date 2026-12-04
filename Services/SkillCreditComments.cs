namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The credit comments a skill must not carry (DYD-1852): credits live in <c>third-party-notices/</c>.
/// A credit comment is an HTML comment, wrapped across lines or not, whose text names a license in
/// parentheses (<c>(MIT)</c>, <c>(Apache-2.0)</c>, ...), opens with <c>Credit:</c> or <c>Credits:</c>,
/// or says a passage was adapted, adopted, ported, vendored or borrowed, with at most two words before
/// <c>from</c> (<c>Adapted from</c>, <c>Adopted unchanged from</c>). A comment is known by its text:
/// whitespace runs collapsed, its delimiters and the space beside them dropped. The guard's write
/// nudge and the repository test over <c>skills/</c> share this reading.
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
    /// A file's text: decoded by its byte-order mark; as UTF-8 when it holds no NUL; otherwise as the
    /// UTF-16 byte order whose decoding is text (every character a printable one, a tab or a line
    /// end, and no lone surrogate). Null when neither is, which is no text.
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
        return new[] { Strict(false), Strict(true) }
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

    // A licence in parentheses: the common SPDX identifiers, with or without a version; an opening
    // Credit: or Credits:; or an attribution verb with at most two words, and any punctuation, before
    // "from".
    [GeneratedRegex(@"\((?:MIT(?:-0)?|ISC|Zlib|Unlicense|0BSD|WTFPL|BSL-1\.0|PSF(?:-2\.0)?|Python-2\.0|PostgreSQL|X11|Artistic-[12]\.0|OFL-1\.1|Apache(?:[- ]License)?(?:[- ]?[12]\.[01])?|BSD(?:[- ]?[0-4][- ]Clause(?:[- ]\w+)?)?|MPL(?:[- ]?[12]\.[01])?|L?GPL(?:[- ]?[23](?:\.[01])?)?(?:[-+][\w-]*)?|AGPL(?:[- ]?3(?:\.0)?)?(?:[-+][\w-]*)?|EPL(?:[- ]?[12]\.0)?|CC0(?:-1\.0)?|CC[- ]BY(?:[- ][\w.-]+)?)\)"
        + @"|^credits?\s*:"
        + @"|\b(?:adapted|adopted|ported|vendored|borrowed)\b(?:[\s,;:()—–-]+[\w'-]+){0,2}?[\s,;:()—–-]+from\b", RegexOptions.IgnoreCase)]
    private static partial Regex CreditRegex();
}
