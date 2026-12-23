namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

/// <summary>
/// The reviewer verdicts in a PR body's <c>## Independent review</c> section, where doctrine puts them
/// verbatim: every line starting <c>PASS</c> or <c>FAIL</c>, a hyphen, en dash or em dash, then
/// <c>rubric/type:</c>, fenced or not. Of the fields after the rubric only <c>candidate</c> and
/// <c>base</c> are read, each the first of its kind, with an optional colon and possibly backticked;
/// any may be missing.
/// </summary>
internal static partial class IndependentReview
{
    /// <summary>The line a writer puts in the section to open a PR before its review.</summary>
    public const string PendingLine = "Pending independent review.";

    public static bool HasSection(string body) => SectionRegex().IsMatch(body);

    public static List<ReviewVerdict> Parse(string body)
    {
        var section = SectionRegex().Match(body);
        if (!section.Success)
            return [];

        return [.. VerdictRegex().Matches(section.Groups["section"].Value).Select(verdict =>
        {
            var fields = verdict.Groups["fields"].Value;
            return new ReviewVerdict(verdict.Groups["verdict"].Value == "PASS",
                verdict.Groups["rubric"].Value.Trim().ToLowerInvariant(),
                Sha(CandidateRegex().Match(fields)), Sha(BaseRegex().Match(fields)), verdict.Value.Trim());
        })];
    }

    /// <summary>
    /// Why <paramref name="body"/> is not one whose review is still pending, or null when it is. Lines are
    /// compared as text, never as rendered Markdown: one section, ending the body, holding
    /// <see cref="PendingLine"/>, the template's closing tag and at most a tool's attribution line. A
    /// <c>rubric/type:</c> anywhere, which every verdict <see cref="Parse"/> reads must hold, is refused,
    /// so no pending body can also be a reviewed one.
    /// </summary>
    public static string? PendingProblem(string body)
    {
        if (body.Contains("rubric/type:", StringComparison.OrdinalIgnoreCase))
            return "the body holds a reviewer verdict ('rubric/type:'), so its review is not pending; "
                + "check a reviewed body without --opening, or take that text out";

        var sections = SectionRegex().Matches(body);
        if (sections.Count != 1)
            return sections.Count == 0
                ? "the body has no '## Independent review' section"
                : $"the body has {sections.Count} '## Independent review' sections, counting code blocks and comments; keep one";

        var section = sections[0];
        var lines = section.Groups["section"].Value.Split('\n').Select(line => line.TrimEnd()).Where(line => line != "").ToArray();
        return section.Index + section.Length == body.Length
            && lines is [PendingLine, "</details>", .. var rest]
            && (rest is [] || rest is [var line] && line.StartsWith("🤖 Generated with ", StringComparison.Ordinal))
                ? null
                : $"the '## Independent review' section must end the body, holding only '{PendingLine}' and then </details>, "
                    + "each on its own line; only a '🤖 Generated with' line may follow";
    }

    private static string? Sha(Match field) => field.Success ? field.Groups["sha"].Value.ToLowerInvariant() : null;

    // The section runs to the next level-one or level-two heading, as dydo pr-ready reads it.
    [GeneratedRegex(@"^##[ \t]+Independent review[ \t]*\r?$(?<section>[\s\S]*?)(?=^#{1,2}[ \t]|\z)",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex SectionRegex();

    [GeneratedRegex(@"^[ \t]*(?<verdict>PASS|FAIL)[ \t]*[-–—][ \t]*rubric/type:(?<rubric>[^;\r\n]*)(?<fields>;[^\r\n]*)",
        RegexOptions.Multiline)]
    private static partial Regex VerdictRegex();

    // A field starts after a semicolon, so prose in Checks naming a "candidate" is not one.
    [GeneratedRegex(@";[ \t]*candidate:?[ \t]+`?(?<sha>[0-9A-Fa-f]{7,40})\b")]
    private static partial Regex CandidateRegex();

    [GeneratedRegex(@";[ \t]*base:?[ \t]+`?(?<sha>[0-9A-Fa-f]{7,40})\b")]
    private static partial Regex BaseRegex();
}
