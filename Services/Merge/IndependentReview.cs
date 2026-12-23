namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

/// <summary>
/// The reviewer verdicts in a PR body's <c>## Independent review</c> section, where doctrine puts them
/// verbatim: every line starting <c>PASS</c> or <c>FAIL</c>, a hyphen, en dash or em dash, then
/// <c>rubric/type:</c>, fenced or not. Of the fields after the rubric only <c>candidate</c>,
/// <c>base</c> and <c>review</c> are read, with an optional colon; any may be missing. The SHAs may be
/// backticked, and the first of its kind counts. Every review field counts: a ticket key, or a link to the ticket.
/// A Review ticket's comments hold the same lines, without a section.
/// </summary>
internal static partial class IndependentReview
{
    /// <summary>The line a writer puts in the section to open a PR before its review.</summary>
    public const string PendingLine = "Pending independent review.";

    public static bool HasSection(string body) => SectionRegex().IsMatch(body);

    public static List<ReviewVerdict> Parse(string body)
    {
        var section = SectionRegex().Match(body);
        return section.Success ? Verdicts(section.Groups["section"].Value) : [];
    }

    /// <summary>Every verdict line in the text.</summary>
    public static List<ReviewVerdict> Verdicts(string text) =>
        [.. VerdictRegex().Matches(text).Select(verdict =>
        {
            var fields = verdict.Groups["fields"].Value;
            return new ReviewVerdict(verdict.Groups["verdict"].Value == "PASS",
                verdict.Groups["rubric"].Value.Trim().ToLowerInvariant(),
                Sha(CandidateRegex().Match(fields)), Sha(BaseRegex().Match(fields)), Tickets(ReviewRegex().Matches(fields)));
        })];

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

    // A Markdown link names its ticket twice, in its text and its URL, and a key counts in any case. In a URL only the ticket's
    // own segment counts, since the title after it can name other tickets. One field that names none makes the whole line unclear.
    private static List<string>? Tickets(MatchCollection fields)
    {
        var named = fields.Select(field => Keys(field.Groups["review"].Value)).ToList();
        if (named.Count == 0)
            return null;
        return named.Any(keys => keys.Count == 0) ? [] : [.. named.SelectMany(keys => keys).Distinct()];
    }

    private static List<string> Keys(string field) =>
        [.. TicketUrlRegex().Matches(field).Select(url => url.Groups["key"].Value.ToUpperInvariant()),
            .. TicketKeyRegex().Matches(UrlRegex().Replace(field, " ")).Select(key => key.Value.ToUpperInvariant())];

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

    [GeneratedRegex(@";[ \t]*review(?![\w/-])[ \t]*:?(?<review>[^;\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex ReviewRegex();

    [GeneratedRegex(@"/issue/(?<key>[A-Z][A-Z0-9]*-[0-9]+)(?![A-Z0-9-])", RegexOptions.IgnoreCase)]
    private static partial Regex TicketUrlRegex();

    [GeneratedRegex(@"https?://[^\s)>\]]+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-[0-9]+\b", RegexOptions.IgnoreCase)]
    private static partial Regex TicketKeyRegex();
}
