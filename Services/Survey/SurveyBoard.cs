namespace DynaDocs.Services.Survey;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

internal static partial class SurveyBoard
{
    public static string Render(LinearBoardRead read, DateTimeOffset now)
    {
        var graph = read.Graph;
        var open = graph.Issues.Where(SurveyRules.IsOpen)
            .OrderBy(issue => read.Details[issue.Id].Created)
            .ThenBy(issue => issue.Identifier, StringComparer.Ordinal).ToList();
        var reviews = ReviewsByWork(read, open);
        var children = open.Where(issue => issue.State.Type == "started").ToLookup(issue => issue.ParentId);
        var time = now.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        var output = new StringBuilder($"dydo survey board {graph.Project.Name} {time}: {open.Count} open");
        foreach (var group in Groups(open, graph.Relations, reviews))
        {
            output.AppendLine().Append($"Group {group.First().Identifier}");
            foreach (var issue in group)
            {
                var details = read.Details[issue.Id];
                var labels = string.Join(", ", issue.Labels.Select(label => label.Name));
                var age = details.AgeInDays(now);
                var holder = issue.State.Type == "started" ? Holder(details) : null;
                output.AppendLine().Append($"  {issue.Identifier} {issue.Title} | {issue.State.Name} [{labels}] | {age}d | holder: {holder ?? "—"}");
                var active = children[issue.Id].Concat(reviews[issue.Id].Where(r => r.State.Type == "started"));
                foreach (var part in active)
                    output.Append($" | now: {part.Identifier} {part.Title}");
                if (reviews[issue.Id].FirstOrDefault(r => r.State.Type == "completed") is { } latest)
                    output.Append($" | review: {Verdict(read.Details[latest.Id])} {latest.Identifier}");
            }
        }

        output.AppendLine().Append("Open shoulds and nits");
        foreach (var issue in open)
        {
            if (HasLabel(issue, "should"))
                output.AppendLine().Append($"  should {issue.Identifier} {read.Details[issue.Id].AgeInDays(now)}d {issue.Title}");
            if (HasLabel(issue, "nit"))
                output.AppendLine().Append($"  nit {issue.Identifier} {issue.Title}");
        }

        output.AppendLine().Append("Linked PRs on open work (one-way status and need for a click unverified)");
        foreach (var issue in open)
        {
            foreach (var attachment in read.Details[issue.Id].Attachments.Where(a => PullRequest().IsMatch(a.Url)))
                output.AppendLine().Append($"  {issue.Identifier} {attachment.Url}");
        }

        return output.ToString();
    }

    private static IEnumerable<IEnumerable<MapIssue>> Groups(
        List<MapIssue> open, List<MapRelation> relations, ILookup<string, MapIssue> reviews)
    {
        var ids = open.Select(issue => issue.Id).ToHashSet();
        var edges = relations.Where(r => r.Type == "blocks" && ids.Contains(r.From) && ids.Contains(r.To))
            .Select(r => (r.From, r.To))
            .Concat(open.Where(i => i.ParentId is not null).Select(i => (i.ParentId!, i.Id)))
            .Concat(reviews.SelectMany(g => g.Where(SurveyRules.IsOpen).Select(r => (g.Key, r.Id))));
        var links = edges.SelectMany(pair => new[] { pair, (pair.Item2, pair.Item1) }).ToLookup(p => p.Item1, p => p.Item2);
        var groups = new Dictionary<string, string>();
        foreach (var issue in open)
        {
            if (groups.ContainsKey(issue.Id))
                continue;
            var pending = new Stack<string>();
            pending.Push(issue.Id);
            while (pending.TryPop(out var id))
            {
                if (groups.TryAdd(id, issue.Id))
                    foreach (var next in links[id])
                        pending.Push(next);
            }
        }
        return open.GroupBy(issue => groups[issue.Id]);
    }

    private static ILookup<string, MapIssue> ReviewsByWork(LinearBoardRead read, List<MapIssue> open)
    {
        var work = open.Where(i => !HasLabel(i, "Review")).ToDictionary(i => i.Id);
        var links = read.Graph.Relations.Select(r => (Review: r.To, Work: r.From))
            .Concat(read.Graph.Relations.Where(r => r.Type == "related").Select(r => (Review: r.From, Work: r.To)))
            .Where(pair => work.ContainsKey(pair.Work)).ToLookup(pair => pair.Review, pair => work[pair.Work]);
        var rounds = read.Graph.Issues.Where(i => HasLabel(i, "Review"))
            .OrderByDescending(i => read.Details[i.Id].Created);
        return rounds.Select(review => (Review: review, Work: ReviewedTicket(review, links[review.Id])))
            .Where(pair => pair.Work is not null).ToLookup(pair => pair.Work!.Id, pair => pair.Review);
    }

    private static MapIssue? ReviewedTicket(MapIssue review, IEnumerable<MapIssue> links)
    {
        var keys = TicketKey().Matches(review.Title).Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var siblings = links.Where(issue => issue.ParentId == review.ParentId)
            .Where(issue => keys.Count == 0 || keys.Contains(issue.Identifier)).DistinctBy(issue => issue.Id).Take(2).ToList();
        return siblings.Count == 1 ? siblings[0] : null;
    }

    private static string Verdict(LinearBoardRead.DetailsForIssue review) =>
        review.Comments.OrderByDescending(c => c.Created)
            .Select(c => VerdictLine().Match(c.Body.TrimStart()))
            .FirstOrDefault(match => match.Success)?.Groups[1].Value ?? "unknown";

    private static string? Holder(LinearBoardRead.DetailsForIssue issue)
    {
        var attachments = issue.Attachments.Where(a => a.Title.StartsWith("T3 · ", StringComparison.Ordinal)
                && a.Url.StartsWith("t3-thread://", StringComparison.Ordinal))
            .Select(a => (a.Created, Url: a.Url));
        var comments = issue.Comments.Select(c => (c.Created, Url: HolderComment().Match(c.Body.Trim()).Groups[1].Value));
        return attachments.Concat(comments).OrderByDescending(link => link.Created)
            .Select(link => link.Url).FirstOrDefault(url => url.Length > 0);
    }

    private static bool HasLabel(MapIssue issue, string name) =>
        issue.Labels.Any(label => label.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-\d+\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TicketKey();

    [GeneratedRegex(@"^(?:#+[ \t]+)?(?:\*\*)?(?:Verdict:[ \t]*(?:\*\*)?[ \t]*)?(PASS|FAIL)\b(?! or\b)")]
    private static partial Regex VerdictLine();

    [GeneratedRegex(@"^(?:T3 · [^\r\n]+?[ \t]+|\[T3 · [^\r\n\]]+\]\()?<?(t3-thread://[^\s<>()\[\]]+)[>)]?$")]
    private static partial Regex HolderComment();

    [GeneratedRegex(@"^https://github\.com/[^/\s]+/[^/\s]+/pull/\d+/?$")]
    private static partial Regex PullRequest();
}
