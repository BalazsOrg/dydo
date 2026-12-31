namespace DynaDocs.Services.Merge;

internal static class PythonGlob
{
    public static bool IsMatch(string path, string pattern)
    {
        var parts = Parts(pattern);
        var (at, part, star, taken) = (0, 0, -1, 0);
        while (at < path.Length)
        {
            if (part < parts.Count && parts[part] == null)
                (star, taken, part) = (part, at, part + 1);
            else if (part < parts.Count && parts[part]!(path[at]))
                (at, part) = (at + 1, part + 1);
            else if (star >= 0)
                (taken, at, part) = (taken + 1, taken + 1, star + 1);
            else
                return false;
        }
        return parts.Skip(part).All(rest => rest == null);
    }

    private static List<Predicate<char>?> Parts(string pattern)
    {
        var parts = new List<Predicate<char>?>();
        for (var at = 0; at < pattern.Length; at++)
        {
            var end = pattern[at] == '[' ? End(pattern, at + 1) : -1;
            var literal = pattern[at];
            parts.Add(literal switch
            {
                '*' => null,
                '?' => _ => true,
                '[' when end > 0 => Set(pattern[(at + 1)..end]),
                _ => one => one == literal
            });
            at = Math.Max(at, end);
        }
        return parts;
    }

    private static int End(string pattern, int start)
    {
        if (start < pattern.Length && pattern[start] == '!')
            start++;
        return start + 1 < pattern.Length ? pattern.IndexOf(']', start + 1) : -1;
    }

    private static Predicate<char> Set(string set)
    {
        var outside = set[0] == '!';
        var ranges = new List<(char Low, char High)>();
        for (var at = outside ? 1 : 0; at < set.Length; at++)
        {
            var isRange = at + 2 < set.Length && set[at + 1] == '-';
            ranges.Add((set[at], isRange ? set[at + 2] : set[at]));
            at += isRange ? 2 : 0;
        }
        return one => ranges.Exists(range => range.Low <= one && one <= range.High) != outside;
    }
}
