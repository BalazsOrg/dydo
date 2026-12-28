namespace DynaDocs.Services.Map;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// Which Reviews judge which ticket, and the verdict of each ticket's newest completed one, all by ticket id.
/// It repeats what the Review tickets say and proves none of it: a round whose ticket or verdict is
/// not plain reads as <c>unknown</c>, and never leaves an older verdict standing.
/// </summary>
internal sealed partial record ReviewRounds(ILookup<string, MapIssue> Open, IReadOnlyDictionary<string, string> Verdicts)
{
    private const string Unknown = "unknown";

    public static ReviewRounds Of(LinearWork read)
    {
        var reviews = read.Issues.Where(IsReview).ToList();
        var notWork = reviews.Select(review => review.Id).Concat(read.OtherReviews).ToHashSet();
        var links = read.Relations.Select(r => (Review: r.To, Work: r.From))
            .Concat(read.Relations.Where(r => r.Type == "related").Select(r => (Review: r.From, Work: r.To)))
            .Where(pair => !notWork.Contains(pair.Work)).Distinct()
            .ToLookup(pair => pair.Review, pair => pair.Work);

        var rounds = new List<Round>();
        foreach (var review in reviews)
        {
            var details = read.Details[review.Id];
            // A Review under a Review is one seat of it: it hands in findings and gives no verdict.
            if (details.Parent?.Labels.Any(IsReviewLabel) == true)
                continue;
            var judged = Judged(review, read.Issues, [.. links[review.Id]]);
            rounds.AddRange(judged.Ids.Select(id => new Round(id, review, details, judged.Certain)));
        }

        return new ReviewRounds(
            rounds.Where(round => round.Certain && round.Review.IsOpen()).ToLookup(round => round.WorkId, round => round.Review),
            rounds.Where(round => round.Review.State.Type == "completed").GroupBy(round => round.WorkId)
                .ToDictionary(group => group.Key, Latest));
    }

    // The keys that open the title, else the parent, else the one linked ticket. A link never outranks the
    // parent: the tickets linked beside a Review are the blockers and shoulds it filed, or the fixes it checked.
    private static (IEnumerable<string> Ids, bool Certain) Judged(MapIssue review, IEnumerable<MapIssue> issues, List<string> linked)
    {
        var named = KeysNamed(review.Identifier, review.Title);
        if (named.Count > 0)
            return (issues.Where(issue => named.Contains(issue.Identifier)).Select(issue => issue.Id), true);

        return review.ParentId is { } parent
            ? ([parent], true)
            : (linked, linked.Count == 1);
    }

    /// <summary>The tickets of its own team that a Review's title opens with.</summary>
    public static HashSet<string> KeysNamed(string identifier, string title)
    {
        var team = identifier[..(identifier.LastIndexOf('-') + 1)];
        return Subject().Match(title).Groups["key"].Captures.Select(key => key.Value)
            .Where(key => key.StartsWith(team, StringComparison.Ordinal)).ToHashSet();
    }

    private static string Latest(IEnumerable<Round> rounds)
    {
        var newest = rounds.OrderByDescending(round => round.Details.Created).Take(2).ToList();
        var tied = newest.Count == 2 && newest[0].Details.Created == newest[1].Details.Created;
        return tied || !newest[0].Certain
            ? $"{Unknown} (which round judged it is unclear)"
            : $"{Verdict(newest[0].Details)} {newest[0].Review.Identifier}";
    }

    private static string Verdict(LinearWork.DetailsForIssue review)
    {
        var declared = review.Comments.Where(comment => !comment.IsReply)
            .SelectMany(comment => Declaration().Matches(comment.Body)).Select(match => match.Groups[1].Value).Distinct().ToList();
        return declared is [var verdict] ? verdict : Unknown;
    }

    private static bool IsReview(MapIssue issue) => issue.Labels.Any(IsReviewLabel);

    private static bool IsReviewLabel(MapLabel label) => label.Name.Equals("Review", StringComparison.OrdinalIgnoreCase);

    // "Review DYD-1 …", "Review r6: DYD-1 …", "Review DYD-1 and DYD-2 …"; a key later in the title is context.
    [GeneratedRegex(@"^\s*(?i:review)\b\s*(?:(?:r|(?i:round)\s+)\d+\s*)?(?:[:·–—-]|(?:of|for)\b)?\s*(?<key>[A-Z][A-Z0-9]*-\d+)\b(?:\s*(?:,(?:\s*and\b)?|&|and\b)\s*(?<key>[A-Z][A-Z0-9]*-\d+)\b)*")]
    private static partial Regex Subject();

    // A line that opens with the verdict: "PASS - rubric/type: …", "## FAIL — 1 blocker", "**PASS** · …",
    // "## Round 1 · PASS with one should". "PASS would need …" is discussion.
    [GeneratedRegex(@"^[#*_ \t]*(?:Verdict:?[*_ \t]*)?(?:Round \d+[*_ \t]*[-–—·:,][*_ \t]*)?(PASS|FAIL)\b[*_]*[ \t]*(?:\r?$|[-–—·:,.;(]|with\b)", RegexOptions.Multiline)]
    private static partial Regex Declaration();

    private sealed record Round(string WorkId, MapIssue Review, LinearWork.DetailsForIssue Details, bool Certain);
}
