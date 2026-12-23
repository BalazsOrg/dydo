namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

/// <summary>
/// The <c>**Door:**</c> line a PR's body opens with. It declares the PR two-way only when it is the body's first line
/// and says <c>two-way</c> alone or as a sentence of its own, and nothing later can take that back: no other line
/// names a door, and one-way is said nowhere. A body can change after its review, so a doubt refuses.
/// </summary>
internal static partial class DoorLine
{
    public static bool IsTwoWay(string body) => Lines(body) is [var first, .. var rest]
        && TwoWayRegex().IsMatch(first) && !rest.Any(DoorRegex().IsMatch) && !SaysOneWay(body);

    public static bool SaysOneWay(string body) => OneWayRegex().IsMatch(body);

    private static string[] Lines(string body) => [.. body.Split('\n', '\r').Select(line => line.TrimEnd()).Where(line => line.Length > 0)];

    [GeneratedRegex(@"\A\*\*Door:\*\*[ \t]+two-way(?:\.(?:[ \t].*)?)?\z", RegexOptions.IgnoreCase)]
    private static partial Regex TwoWayRegex();

    // However it is joined: a hyphen of any kind, a space, an underscore, a line end or an invisible character.
    [GeneratedRegex(@"(?<![a-z])one[\W_]{0,3}way(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex OneWayRegex();

    [GeneratedRegex(@"(?<![a-z])doors?(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex DoorRegex();
}
