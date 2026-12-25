namespace DynaDocs.Services.Merge;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The <c>**Door:**</c> line a PR's body opens with. It declares the PR two-way only when it is the body's first line
/// and says <c>two-way</c> alone or as a sentence of its own, and the body has the words one-way nowhere, and door and
/// two-way nowhere else. A body can change after its review, so a doubt refuses; one put in other words is the
/// reviewer's to catch.
/// </summary>
internal static partial class DoorLine
{
    private const int Shown = 100;

    public static bool OpensTwoWay(string body) => Declares(body, body.Length - body.TrimStart('\n', '\r', ' ', '\t').Length);

    /// <summary>The words that say one-way, in their line, or null.</summary>
    public static string? OneWay(string body) => OneWayRegex().Matches(body).Select(said => Quoted(body, said)).FirstOrDefault();

    /// <summary>The words that speak of the door beside the line that declares it, in their line, or null.</summary>
    public static string? Again(string body) => Beside(body, TwoWayWordsRegex().Matches(body)) ?? Beside(body, DoorRegex().Matches(body));

    // One match is the declaration's own: the one in a line that declares, else the first.
    private static string? Beside(string body, IReadOnlyList<Match> said)
    {
        var own = said.FirstOrDefault(one => Declares(body, one.Index)) ?? said.FirstOrDefault();
        return said.Where(one => one != own).Select(one => Quoted(body, one)).FirstOrDefault();
    }

    private static bool Declares(string body, int index) => TwoWayRegex().IsMatch(body[LineStart(body, index)..LineEnd(body, index)].TrimEnd());

    private static int LineStart(string body, int index) => index == 0 ? 0 : body.LastIndexOfAny(['\n', '\r'], index - 1) + 1;

    private static int LineEnd(string body, int index) => body.IndexOfAny(['\n', '\r'], index) is >= 0 and var end ? end : body.Length;

    // The words may cross a line end, and their line may be long: what is shown always holds all of them.
    private static string Quoted(string body, Match said)
    {
        var (from, to) = (LineStart(body, said.Index), LineEnd(body, said.Index + said.Length));
        var start = Math.Clamp(said.Index - ((Shown - said.Length) / 2), from, Math.Max(from, to - Shown));
        var end = Math.Min(to, start + Shown);
        // A cut through a character that is written as two keeps all of it.
        start -= start > from && char.IsLowSurrogate(body[start]) ? 1 : 0;
        end += end < to && char.IsLowSurrogate(body[end]) ? 1 : 0;
        var plain = string.Concat(body[start..end].EnumerateRunes().Select(one => Disguises(one) ? " " : one.ToString())).Trim();
        return (start > from ? "..." : "") + plain + (end < to ? "..." : "");
    }

    // What breaks the refusal's line, reverses it or hides in it.
    private static bool Disguises(Rune one) => Disguise.IsInvisible(one)
        || Rune.GetUnicodeCategory(one) is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    [GeneratedRegex(@"\A\*\*Door:\*\*[ \t]+two-way(?:\.(?:[ \t].*)?)?\z", RegexOptions.IgnoreCase)]
    private static partial Regex TwoWayRegex();

    // However the words are joined: a hyphen of any kind, a space, an underscore, a line end or an invisible character.
    [GeneratedRegex(@"(?<![a-z])one[\W_]{0,4}way(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex OneWayRegex();

    [GeneratedRegex(@"(?<![a-z])two[\W_]{0,4}way(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex TwoWayWordsRegex();

    [GeneratedRegex(@"(?<![a-z])doors?(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex DoorRegex();
}
