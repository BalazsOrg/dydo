namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

/// <summary>
/// The <c>**Door:**</c> line a PR's body opens with. It declares the PR two-way only when it is the body's first
/// line, says <c>two-way</c> alone or as a sentence of its own, names no one-way part and is the body's only door
/// line. So a line inside a comment, a code block or a quote never counts.
/// </summary>
internal static partial class DoorLine
{
    public static bool IsTwoWay(string body) => Lines(body) is [var first, .. var rest]
        && TwoWayRegex().IsMatch(first) && !OneWayRegex().IsMatch(first) && !rest.Any(DoorRegex().IsMatch);

    /// <summary>Whether the body plainly says one-way, which only words the refusal.</summary>
    public static bool IsOneWay(string body) => Lines(body) is [var first, ..] && DoorRegex().Match(first) is { Success: true } door
        && first[door.Length..].TrimStart().StartsWith("one-way", StringComparison.OrdinalIgnoreCase);

    private static string[] Lines(string body) => [.. body.Split('\n', '\r').Select(line => line.TrimEnd()).Where(line => line.Length > 0)];

    [GeneratedRegex(@"\A\*\*Door:\*\*[ \t]+two-way(?:\.(?:[ \t].*)?)?\z", RegexOptions.IgnoreCase)]
    private static partial Regex TwoWayRegex();

    [GeneratedRegex(@"one\W?way", RegexOptions.IgnoreCase)]
    private static partial Regex OneWayRegex();

    [GeneratedRegex(@"\A\W*door\b\W*:\W*", RegexOptions.IgnoreCase)]
    private static partial Regex DoorRegex();
}
