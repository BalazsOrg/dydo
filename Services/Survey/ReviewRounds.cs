namespace DynaDocs.Services.Survey;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// Which Reviews judge which ticket, and the verdict of each ticket's newest completed one, all by ticket id.
/// It repeats what the Review tickets say and proves none of it: a round whose ticket or verdict is
/// not plain reads as <c>unknown</c>, and never leaves an older verdict standing.
/// </summary>
internal sealed partial record ReviewRounds(ILookup<string, MapIssue> Open, IReadOnlyDictionary<string, string> Verdicts)
{
    private const string Unknown = "unknown";

    public static ReviewRounds Of(LinearBoardRead read)
    {
        var graph = read.Graph;
        var issues = graph.Issues.Concat(graph.External).ToDictionary(issue => issue.Id);
        var links = graph.Relations.Select(r => (Review: r.To, Work: r.From))
            .Concat(graph.Relations.Where(r => r.Type == "related").Select(r => (Review: r.From, Work: r.To)))
            .ToLookup(pair => pair.Review, pair => issues[pair.Work]);

        var rounds = new List<Round>();
        foreach (var review in graph.Issues.Where(IsReview))
        {
            var details = read.Details[review.Id];
            // A Review under a Review is one seat of it: it hands in findings and gives no verdict.
            if (details.ParentLabels.Any(IsReviewLabel))
                continue;
            var judged = Judged(review, issues.Values, [.. links[review.Id].Where(issue => !IsReview(issue)).DistinctBy(issue => issue.Id)]);
            rounds.AddRange(judged.Ids.Select(id => new Round(id, review, details, judged.Certain)));
        }

        return new ReviewRounds(
            rounds.Where(round => round.Certain && SurveyRules.IsOpen(round.Review)).ToLookup(round => round.WorkId, round => round.Review),
            rounds.Where(round => round.Review.State.Type == "completed").GroupBy(round => round.WorkId)
                .ToDictionary(group => group.Key, Latest));
    }

    // The title's own words come first, then a link to a ticket beside the Review, then its parent.
    private static (IEnumerable<string> Ids, bool Certain) Judged(MapIssue review, IEnumerable<MapIssue> issues, List<MapIssue> linked)
    {
        var team = review.Identifier[..(review.Identifier.LastIndexOf('-') + 1)];
        var named = Subject().Match(review.Title).Groups["key"].Captures.Select(key => key.Value)
            .Where(key => key.StartsWith(team, StringComparison.Ordinal)).ToHashSet();
        if (named.Count > 0)
            return (issues.Where(issue => named.Contains(issue.Identifier)).Select(issue => issue.Id), true);

        var beside = linked.Where(issue => issue.ParentId == review.ParentId).ToList();
        if (beside.Count == 0 && review.ParentId is { } parent)
            return ([parent], true);

        var candidates = beside.Count > 0 ? beside : linked;
        return (candidates.Select(issue => issue.Id), candidates.Count == 1);
    }

    private static string Latest(IEnumerable<Round> rounds)
    {
        var newest = rounds.OrderByDescending(round => round.Details.Created).Take(2).ToList();
        var tied = newest.Count == 2 && newest[0].Details.Created == newest[1].Details.Created;
        return tied || !newest[0].Certain
            ? $"{Unknown} (which round judged it is unclear)"
            : $"{Verdict(newest[0].Details)} {newest[0].Review.Identifier}";
    }

    private static string Verdict(LinearBoardRead.DetailsForIssue review)
    {
        var declared = review.Comments.Where(comment => !comment.IsReply)
            .SelectMany(comment => Declaration().Matches(comment.Body)).Select(match => match.Groups[1].Value).Distinct().ToList();
        return declared is [var verdict] ? verdict : Unknown;
    }

    private static bool IsReview(MapIssue issue) => issue.Labels.Any(IsReviewLabel);

    private static bool IsReviewLabel(MapLabel label) => label.Name.Equals("Review", StringComparison.OrdinalIgnoreCase);

    // "Review DYD-1 …", "Review r6: DYD-1 …", "Review DYD-1 and DYD-2 …"; a key later in the title is context.
    [GeneratedRegex(@"^\s*(?i:review)\b\s*(?:(?:r|(?i:round)\s+)\d+\s*)?(?:[:·–—-]|(?:of|for)\b)?\s*(?<key>[A-Z][A-Z0-9]*-\d+)\b(?:\s*(?:,|&|and\b)\s*(?<key>[A-Z][A-Z0-9]*-\d+)\b)*")]
    private static partial Regex Subject();

    // A line that opens with the verdict: "PASS - rubric/type: …", "## FAIL — 1 blocker", "**PASS** · …",
    // "## Round 1 · PASS with one should". "PASS would need …" is discussion.
    [GeneratedRegex(@"^[#*_ \t]*(?:Verdict:?[*_ \t]*)?(?:Round \d+[*_ \t]*[-–—·:,][*_ \t]*)?(PASS|FAIL)\b[*_]*[ \t]*(?:\r?$|[-–—·:,.;(]|with\b)", RegexOptions.Multiline)]
    private static partial Regex Declaration();

    private sealed record Round(string WorkId, MapIssue Review, LinearBoardRead.DetailsForIssue Details, bool Certain);
}
