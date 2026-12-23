namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

/// <summary>
/// The <c>**Door:**</c> line a PR's body opens with. It declares the PR two-way only when it is the body's first line
/// and says <c>two-way</c> alone or as a sentence of its own, and the body has the words one-way nowhere, two-way
/// nowhere else and door in no later line. A body can change after its review, so a doubt refuses; one put in other
/// words is the reviewer's to catch.
/// </summary>
internal static partial class DoorLine
{
    private const int Shown = 100;

    public static bool OpensTwoWay(string body) => TwoWayRegex().IsMatch(LineAt(body, body.Length - body.TrimStart('\n', '\r', ' ', '\t').Length));

    /// <summary>The line that says one-way, or null.</summary>
    public static string? OneWay(string body) => Line(body, OneWayRegex().Matches(body), 0);

    /// <summary>The line that speaks of the door again after the one that declares it, or null.</summary>
    public static string? Again(string body) => Line(body, TwoWayWordsRegex().Matches(body), 1) ?? Line(body, DoorRegex().Matches(body), 1);

    private static string? Line(string body, MatchCollection said, int after) => said.Count <= after ? null : Quoted(LineAt(body, said[after].Index));

    private static string LineAt(string body, int index)
    {
        var start = index == 0 ? 0 : body.LastIndexOfAny(['\n', '\r'], index - 1) + 1;
        var end = body.IndexOfAny(['\n', '\r'], index);
        return body[start..(end < 0 ? body.Length : end)].TrimEnd();
    }

    private static string Quoted(string line)
    {
        var plain = string.Concat(line.Select(one => char.IsControl(one) ? ' ' : one)).Trim();
        return plain.Length > Shown ? plain[..Shown] + "..." : plain;
    }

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
