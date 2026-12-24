namespace DynaDocs.Services.Merge;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Python's <c>fnmatchcase</c>, which DYTEST matches its patterns with: <c>*</c> is any text, folders included, <c>?</c> any
/// character, and <c>[a-c]</c> or <c>[!a-c]</c> one character in or outside a set. An unclosed <c>[</c> is itself.
/// </summary>
internal static class PythonGlob
{
    public static bool IsMatch(string path, string pattern) => Regex.IsMatch(path, Translate(pattern), RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static string Translate(string pattern)
    {
        var text = new StringBuilder(@"\A");
        for (var at = 0; at < pattern.Length; at++)
        {
            var end = pattern[at] == '[' ? End(pattern, at + 1) : -1;
            text.Append(pattern[at] switch
            {
                '*' => ".*",
                '?' => ".",
                '[' when end > 0 => Set(pattern[(at + 1)..end]),
                var other => Regex.Escape(other.ToString())
            });
            at = end > 0 ? end : at;
        }
        return text.Append(@"\z").ToString();
    }

    // The ] that closes the set opened before start; one right after the [ or the ! belongs to the set.
    private static int End(string pattern, int start)
    {
        if (start < pattern.Length && pattern[start] == '!')
            start++;
        return start + 1 < pattern.Length ? pattern.IndexOf(']', start + 1) : -1;
    }

    private static string Set(string set)
    {
        var outside = set[0] == '!';
        var members = new StringBuilder();
        for (var at = outside ? 1 : 0; at < set.Length; at++)
        {
            var isRange = at + 2 < set.Length && set[at + 1] == '-';
            var (low, high) = (set[at], isRange ? set[at + 2] : set[at]);
            // Python drops a range that runs backwards.
            if (low <= high)
                members.Append($@"\u{(int)low:x4}-\u{(int)high:x4}");
            at += isRange ? 2 : 0;
        }
        if (members.Length == 0)
            return outside ? "." : "(?!)";
        return $"[{(outside ? "^" : "")}{members}]";
    }
}
