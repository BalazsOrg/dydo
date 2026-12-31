namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

internal static partial class IndependentReview
{
    public const string PendingLine = "Pending independent review.";

    public static bool HasSection(string body) => SectionRegex().IsMatch(body);

    public static string WithoutReviewFields(string body) => VerdictRegex().Replace(body, line => ReviewRegex().Replace(line.Value, ""));

    public static List<ReviewVerdict> Parse(string body)
    {
        var sections = SectionRegex().Matches(body).Select(section => section.Groups["section"].Value).ToList();
        return [.. sections.Take(1).SelectMany(Passes), .. sections.SelectMany(Fails)];
    }

    public static List<ReviewVerdict> OfComment(string comment) =>
        [.. Passes(comment), .. Fails(VerdictRegex().Replace(comment.TrimStart(), line => line.Groups["verdict"].Value == "PASS" ? "" : line.Value))];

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

    private static IEnumerable<ReviewVerdict> Passes(string text) =>
        VerdictRegex().Matches(text).Where(line => line.Groups["verdict"].Value == "PASS").Select(line =>
        {
            var fields = line.Groups["fields"].Value;
            var clear = Shas(AnyCandidateRegex().Matches(fields)).Count <= 1 && Shas(AnyBaseRegex().Matches(fields)).Count <= 1;
            return new ReviewVerdict(true, line.Groups["rubric"].Value.Trim().ToLowerInvariant(), clear ? Shas(CandidateRegex().Matches(fields)).FirstOrDefault() : null,
                Shas(BaseRegex().Matches(fields)).FirstOrDefault(), Tickets(ReviewRegex().Matches(fields)));
        });

    private static IEnumerable<ReviewVerdict> Fails(string text) =>
        FailRegex().Matches(text).SelectMany(found => Shas(CommitRegex().Matches(found.Value))).Select(commit => new ReviewVerdict(false, "", commit, null, null));

    private static List<string> Shas(MatchCollection fields) => [.. fields.Select(field => field.Groups["sha"].Value.ToLowerInvariant()).Distinct()];

    private static List<string>? Tickets(MatchCollection fields)
    {
        var named = fields.Select(field => TicketRegex().Match(field.Groups["review"].Value).Groups["key"].Captures
            .Select(key => key.Value.ToUpperInvariant()).Distinct().ToList()).ToList();
        if (named.Count == 0)
            return null;
        return named.All(keys => keys.Count == 1) ? [.. named.SelectMany(keys => keys).Distinct()] : [];
    }

    [GeneratedRegex(@"^##[ \t]+Independent review[ \t]*\r?$(?<section>[\s\S]*?)(?=^#{1,2}[ \t]|\z)",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex SectionRegex();

    [GeneratedRegex(@"\A[^\r\n]*(?<![A-Za-z0-9])FAIL(?![A-Za-z0-9])[\s\S]*"
        + @"|^[\W_-[\r\n]]*(?:\d+[.)][\W_-[\r\n]]*)?(?:(?i:verdict)[\W_-[\r\n]]*)?FAIL(?![A-Za-z0-9])[^\r\n]*", RegexOptions.Multiline)]
    private static partial Regex FailRegex();

    [GeneratedRegex(@"(?<![A-Za-z0-9])(?<sha>[0-9A-Fa-f]{7,40})(?![A-Za-z0-9])")]
    private static partial Regex CommitRegex();

    [GeneratedRegex(@"^[ \t]*`?(?<verdict>PASS|FAIL)[ \t]*[-–—][ \t]*rubric/type:(?<rubric>[^;\r\n]*)(?<fields>;[^\r\n]*?)`?[ \t]*\r?$",
        RegexOptions.Multiline)]
    private static partial Regex VerdictRegex();

    [GeneratedRegex(@";[ \t]*candidate:?[ \t]+`?(?<sha>[0-9A-Fa-f]{7,40})\b")]
    private static partial Regex CandidateRegex();

    [GeneratedRegex(@";[ \t]*base:?[ \t]+`?(?<sha>[0-9A-Fa-f]{7,40})\b")]
    private static partial Regex BaseRegex();

    [GeneratedRegex(@";[ \t]*candidate:?[ \t]+`?(?<sha>[0-9A-F]{7,40})\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnyCandidateRegex();

    [GeneratedRegex(@";[ \t]*base:?[ \t]+`?(?<sha>[0-9A-F]{7,40})\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnyBaseRegex();

    [GeneratedRegex(@";[ \t]*review(?![\w/-])[ \t]*:?(?<review>[^;\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex ReviewRegex();

    private const string Key = "(?<key>[A-Z][A-Z0-9]*-[0-9]+)";
    private const string Url = "https://linear\\.app/[a-z0-9-]+/issue/" + Key + "(?:/[a-z0-9-]*)?(?:#[a-z0-9-]+)?";
    private const string Link = "(?:" + Url + "|<" + Url + ">)";

    [GeneratedRegex(@"\A[ \t]*(?:" + Key + "|" + Link + @"|\[(?:" + Key + "|" + Url + @")\]\(" + Link + @"\))\.?[ \t]*\z", RegexOptions.IgnoreCase)]
    private static partial Regex TicketRegex();
}
