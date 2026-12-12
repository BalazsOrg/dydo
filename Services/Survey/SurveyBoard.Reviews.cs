namespace DynaDocs.Services.Survey;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

internal static partial class SurveyBoard
{
    private static (ILookup<string, MapIssue> Open, Dictionary<string, string> Verdicts) ReviewsByWork(LinearBoardRead read)
    {
        var graph = read.Graph;
        var issues = graph.Issues.Concat(graph.External).ToDictionary(i => i.Id);
        var links = graph.Relations.Select(r => (Review: r.To, Work: r.From))
            .Concat(graph.Relations.Where(r => r.Type == "related").Select(r => (Review: r.From, Work: r.To)))
            .ToLookup(pair => pair.Review, pair => issues[pair.Work]);
        var rounds = graph.Issues.Where(i => HasLabel(i, "Review"))
            .SelectMany(review => Candidates(review, links[review.Id], issues)).ToList();
        var open = rounds.Where(r => r.Certain && SurveyRules.IsOpen(r.Review))
            .ToLookup(r => r.WorkId, r => r.Review);
        var verdicts = rounds.Where(r => r.Review.State.Type == "completed")
            .GroupBy(r => r.WorkId).ToDictionary(g => g.Key, g => LatestVerdict(g, read));
        return (open, verdicts);
    }

    private static IEnumerable<Round> Candidates(
        MapIssue review, IEnumerable<MapIssue> links, Dictionary<string, MapIssue> issues)
    {
        var siblings = links.Where(i => i.ParentId == review.ParentId && !HasLabel(i, "Review"))
            .DistinctBy(i => i.Id).ToList();
        var keys = TicketKey().Matches(review.Title).Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var named = siblings.Where(i => keys.Contains(i.Identifier)).ToList();
        var targets = named.Count > 0 ? named : siblings;
        var root = review.ParentId is null ||
            (issues.TryGetValue(review.ParentId, out var parent) && !HasLabel(parent, "Review"));
        var certain = root && targets.Count == 1 && (keys.Count == 0 || named.Count == 1);
        return targets.Select(i => new Round(i.Id, review, certain));
    }

    private static string LatestVerdict(IEnumerable<Round> rounds, LinearBoardRead read)
    {
        var latest = rounds.OrderByDescending(r => read.Details[r.Review.Id].Created).Take(2).ToList();
        var review = latest[0].Review;
        var details = read.Details[review.Id];
        if (!latest[0].Certain || (latest.Count == 2 && read.Details[latest[1].Review.Id].Created == details.Created))
            return "unknown (ambiguous round)";

        var scopes = review.Labels.Select(l => l.Name)
            .Where(s => s is "Leaf evidence check" or "Ticket review" or "Feature / Milestone" or "Inquisition").ToList();
        var verdict = scopes.Count == 1 ? RootVerdict(details, scopes[0]) : "unknown";
        return $"{verdict} {review.Identifier}";
    }

    private static string RootVerdict(LinearBoardRead.DetailsForIssue review, string scope)
    {
        var holder = RecordedHolder(review);
        if (holder is null)
            return "unknown";

        var records = review.Comments.Where(c => !c.IsReply && c.Created >= holder.Created)
            .Select(c => c.Body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(lines => (Lines: lines, Verdict: StructuredVerdict(lines, scope)))
            .Where(record => record.Verdict is not null).Take(2).ToList();
        if (records.Count != 1 || HolderComment().Match(records[0].Lines[^1]).Groups[1].Value != holder.Url)
            return "unknown";
        return records[0].Verdict!;
    }

    private static string? StructuredVerdict(string[] lines, string scope)
    {
        var first = lines.FirstOrDefault(line => !line.StartsWith('#')
            && !line.Equals($"Scope: {scope}", StringComparison.OrdinalIgnoreCase));
        if (first is null || !lines.Any(line => line.Contains(scope, StringComparison.OrdinalIgnoreCase)))
            return null;
        var blocker = lines.Any(line => Blocker().IsMatch(line));
        var passes = lines.Count(line => PassLine().IsMatch(line));
        return VerdictHeading().Match(first).Groups[1].Value switch
        {
            "FAIL" when blocker && passes == 0 => "FAIL",
            "PASS" when !blocker && passes == 1 => "PASS",
            _ => null,
        };
    }

    [GeneratedRegex(@"^(?:\*\*)?(?:Verdict:[ \t]*(?:\*\*)?[ \t]*)?(PASS|FAIL)(?:\*\*)?(?:$|[ \t]*[-–—:,.])")]
    private static partial Regex VerdictHeading();

    [GeneratedRegex(@"^(?:[-*#\d. \t]+)?[Bb]locker\b")]
    private static partial Regex Blocker();

    [GeneratedRegex(@"^PASS [-–—] rubric/type: (?:code|docs|merge); candidate [a-fA-F0-9]{40}; base [a-fA-F0-9]{40}$")]
    private static partial Regex PassLine();

    private sealed record Round(string WorkId, MapIssue Review, bool Certain);
}
