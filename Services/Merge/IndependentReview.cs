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

    private static string? Sha(Match field) => field.Success ? field.Groups["sha"].Value.ToLowerInvariant() : null;

    // A Markdown link names its ticket twice, in its text and its URL. In a URL only the ticket's own segment counts, in any
    // case, since the title after it can name other tickets. One field that names none makes the whole line unclear.
    private static List<string>? Tickets(MatchCollection fields)
    {
        var named = fields.Select(field => Keys(field.Groups["review"].Value)).ToList();
        if (named.Count == 0)
            return null;
        return named.Any(keys => keys.Count == 0) ? [] : [.. named.SelectMany(keys => keys).Distinct()];
    }

    private static List<string> Keys(string field) =>
        [.. TicketUrlRegex().Matches(field).Select(url => url.Groups["key"].Value.ToUpperInvariant()),
            .. TicketKeyRegex().Matches(UrlRegex().Replace(field, " ")).Select(key => key.Value)];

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

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-[0-9]+\b")]
    private static partial Regex TicketKeyRegex();
}
