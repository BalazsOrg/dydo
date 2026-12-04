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
    /// A file's text, decoded by its byte-order mark, or as UTF-16 when NULs fill every other byte, or
    /// as UTF-8; null for any other file holding NULs, which is no text.
    /// </summary>
    public static string? Decode(byte[] bytes)
    {
        using (var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true))
        {
            var text = reader.ReadToEnd();
            if (reader.CurrentEncoding is not UTF8Encoding || !bytes.Contains((byte)0))
                return text;
        }
        if (bytes.Length % 2 == 0 && NulsOnly(bytes, 1))
            return Encoding.Unicode.GetString(bytes);
        if (bytes.Length % 2 == 0 && NulsOnly(bytes, 0))
            return Encoding.BigEndianUnicode.GetString(bytes);
        return null;
    }

    // Every NUL sits at this parity, and every byte at the other parity is not one.
    private static bool NulsOnly(byte[] bytes, int parity)
    {
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == 0 && i % 2 != parity)
                return false;
        }
        return true;
    }

    [GeneratedRegex(@"<!--([\s\S]*?)-->")]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\((?:MIT|ISC|Unlicense|0BSD|Apache(?:[- ]License)?[- ]?2\.0|BSD[- ]?[0-4][- ]Clause|MPL[- ]?[12]\.[01]|L?GPL[- ]?[23](?:\.[01])?(?:[-+][\w-]*)?|AGPL[- ]?3(?:\.0)?(?:[-+][\w-]*)?|EPL[- ]?[12]\.0|CC[- ]BY(?:[- ][\w.-]+)?)\)"
        + @"|^credits?\s*:"
        + @"|\b(?:adapted|adopted|ported|vendored|borrowed)\b(?:\s+[\w-]+){0,2}?\s+from\b", RegexOptions.IgnoreCase)]
    private static partial Regex CreditRegex();
}
