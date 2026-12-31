namespace DynaDocs.Services.Merge;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

internal static partial class DoorLine
{
    private const int Shown = 100;

    public static bool OpensTwoWay(string body) => Declares(body, body.Length - body.TrimStart('\n', '\r', ' ', '\t').Length);

    public static string? OneWay(string body) => OneWayRegex().Matches(body).Select(said => Quoted(body, said)).FirstOrDefault();

    public static string? Again(string body) => Beside(body, TwoWayWordsRegex().Matches(body)) ?? Beside(body, DoorRegex().Matches(body));

    private static string? Beside(string body, IReadOnlyList<Match> said)
    {
        var own = said.FirstOrDefault(one => Declares(body, one.Index)) ?? said.FirstOrDefault();
        return said.Where(one => one != own).Select(one => Quoted(body, one)).FirstOrDefault();
    }

    private static bool Declares(string body, int index) => TwoWayRegex().IsMatch(body[LineStart(body, index)..LineEnd(body, index)].TrimEnd());

    private static int LineStart(string body, int index) => index == 0 ? 0 : body.LastIndexOfAny(['\n', '\r'], index - 1) + 1;

    private static int LineEnd(string body, int index) => body.IndexOfAny(['\n', '\r'], index) is >= 0 and var end ? end : body.Length;

    private static string Quoted(string body, Match said)
    {
        var (from, to) = (LineStart(body, said.Index), LineEnd(body, said.Index + said.Length));
        var start = Math.Clamp(said.Index - ((Shown - said.Length) / 2), from, Math.Max(from, to - Shown));
        var end = Math.Min(to, start + Shown);
        start -= start > from && char.IsLowSurrogate(body[start]) ? 1 : 0;
        end += end < to && char.IsLowSurrogate(body[end]) ? 1 : 0;
        var plain = string.Concat(body[start..end].EnumerateRunes().Select(one => Disguises(one) ? " " : one.ToString())).Trim();
        return (start > from ? "..." : "") + plain + (end < to ? "..." : "");
    }

    private static bool Disguises(Rune one) => Disguise.IsInvisible(one)
        || Rune.GetUnicodeCategory(one) is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    [GeneratedRegex(@"\A\*\*Door:\*\*[ \t]+two-way(?:\.(?:[ \t].*)?)?\z", RegexOptions.IgnoreCase)]
    private static partial Regex TwoWayRegex();

    [GeneratedRegex(@"(?<![a-z])one[\W_]{0,4}way(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex OneWayRegex();

    [GeneratedRegex(@"(?<![a-z])two[\W_]{0,4}way(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex TwoWayWordsRegex();

    [GeneratedRegex(@"(?<![a-z])doors?(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex DoorRegex();
}
