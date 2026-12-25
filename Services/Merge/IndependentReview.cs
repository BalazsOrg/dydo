namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

/// <summary>
/// The reviewer verdicts in a PR body's <c>## Independent review</c> section, where doctrine puts them
/// verbatim: every line starting <c>PASS</c> or <c>FAIL</c>, a hyphen, en dash or em dash, then
/// <c>rubric/type:</c>, fenced, set as code or neither. Of the fields after the rubric only <c>candidate</c>,
/// <c>base</c> and <c>review</c> are read, with an optional colon; any may be missing. The SHAs may be
/// backticked. Every field counts, so a line can contradict itself. A review field is a ticket key or a link to the ticket.
/// A Review ticket's comments hold the same lines, without a section.
/// </summary>
internal static partial class IndependentReview
{
    /// <summary>The line a writer puts in the section to open a PR before its review.</summary>
    public const string PendingLine = "Pending independent review.";

    public static bool HasSection(string body) => SectionRegex().IsMatch(body);

    /// <summary>The body less every verdict line's review fields, whose keys name Reviews and not the PR's ticket.</summary>
    public static string WithoutReviewFields(string body) => VerdictRegex().Replace(body, line => ReviewRegex().Replace(line.Value, ""));

    public static List<ReviewVerdict> Parse(string body)
    {
        var section = SectionRegex().Match(body);
        return section.Success ? Verdicts(section.Groups["section"].Value) : [];
    }

    /// <summary>Every verdict line in the text.</summary>
    public static List<ReviewVerdict> Verdicts(string text) =>
        [.. VerdictRegex().Matches(text).SelectMany(Verdicts)];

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

    // A line that names two commits or two bases contradicts itself: a PASS then counts for neither commit, and a FAIL for each.
    private static IEnumerable<ReviewVerdict> Verdicts(Match verdict)
    {
        var fields = verdict.Groups["fields"].Value;
        var (candidates, bases) = (Shas(CandidateRegex().Matches(fields)), Shas(BaseRegex().Matches(fields)));
        var pass = verdict.Groups["verdict"].Value == "PASS";
        string?[] judged = pass && (candidates.Count > 1 || bases.Count > 1) ? [null] : [.. candidates.DefaultIfEmpty()];
        return judged.Select(candidate => new ReviewVerdict(pass, verdict.Groups["rubric"].Value.Trim().ToLowerInvariant(),
            candidate, bases.FirstOrDefault(), Tickets(ReviewRegex().Matches(fields))));
    }

    private static List<string> Shas(MatchCollection fields) => [.. fields.Select(field => field.Groups["sha"].Value.ToLowerInvariant()).Distinct()];

    // Each field is one of the exact forms people write: a key, a Linear link, or a Markdown link of either, in any case. Any other
    // text, or two tickets in one link, makes the whole line unclear rather than being searched for a key.
    private static List<string>? Tickets(MatchCollection fields)
    {
        var named = fields.Select(field => TicketRegex().Match(field.Groups["review"].Value).Groups["key"].Captures
            .Select(key => key.Value.ToUpperInvariant()).Distinct().ToList()).ToList();
        if (named.Count == 0)
            return null;
        return named.All(keys => keys.Count == 1) ? [.. named.SelectMany(keys => keys).Distinct()] : [];
    }

    // The section runs to the next level-one or level-two heading, as dydo pr-ready reads it.
    [GeneratedRegex(@"^##[ \t]+Independent review[ \t]*\r?$(?<section>[\s\S]*?)(?=^#{1,2}[ \t]|\z)",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex SectionRegex();

    // The whole line may be set as code.
    [GeneratedRegex(@"^[ \t]*`?(?<verdict>PASS|FAIL)[ \t]*[-–—][ \t]*rubric/type:(?<rubric>[^;\r\n]*)(?<fields>;[^\r\n]*?)`?[ \t]*\r?$",
        RegexOptions.Multiline)]
    private static partial Regex VerdictRegex();

    // A field starts after a semicolon, so prose in Checks naming a "candidate" is not one.
    [GeneratedRegex(@";[ \t]*candidate:?[ \t]+`?(?<sha>[0-9A-Fa-f]{7,40})\b")]
    private static partial Regex CandidateRegex();

    [GeneratedRegex(@";[ \t]*base:?[ \t]+`?(?<sha>[0-9A-Fa-f]{7,40})\b")]
    private static partial Regex BaseRegex();

    [GeneratedRegex(@";[ \t]*review(?![\w/-])[ \t]*:?(?<review>[^;\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex ReviewRegex();

    private const string Key = "(?<key>[A-Z][A-Z0-9]*-[0-9]+)";
    private const string Url = "https://linear\\.app/[a-z0-9-]+/issue/" + Key + "(?:/[a-z0-9-]*)?(?:#[a-z0-9-]+)?";
    private const string Link = "(?:" + Url + "|<" + Url + ">)";

    [GeneratedRegex(@"\A[ \t]*(?:" + Key + "|" + Link + @"|\[(?:" + Key + "|" + Url + @")\]\(" + Link + @"\))\.?[ \t]*\z", RegexOptions.IgnoreCase)]
    private static partial Regex TicketRegex();
}
