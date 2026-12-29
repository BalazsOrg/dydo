namespace DynaDocs.Services.Survey;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// The board <c>dydo survey board</c> prints: the findings, a Project's open work by group, its open shoulds and
/// nits, and what waits on the user. It says what Linear records and vouches for none of it.
/// </summary>
internal static partial class SurveyBoard
{
    public static string Render(LinearBoardRead read, int shouldDays, DateTimeOffset now)
    {
        var details = read.Work.Details;
        var open = read.Work.Issues.Where(issue => issue.IsOpen())
            .OrderBy(issue => details[issue.Id].Created)
            .ThenBy(issue => issue.Identifier, StringComparer.Ordinal).ToList();
        var work = new RunningWork(read.Work, now);
        var findings = new BoardFindings(read, work, shouldDays, now);
        var inside = new WorkInside(read);
        var time = now.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        var output = new StringBuilder($"dydo survey board {read.Project.Name} {time}: {open.Count} open");
        Section("Findings", findings.Lines().DefaultIfEmpty("none"));

        foreach (var group in Groups(open, read.Work.Relations, work.Rounds.Open))
        {
            output.AppendLine().Append($"Group {group.First().Identifier}");
            foreach (var issue in group)
            {
                output.AppendLine().Append($"  {issue.Identifier} {issue.Title} | {issue.State.Name} [{string.Join(", ", issue.Labels.Select(label => label.Name))}]");
                output.Append($" | {details[issue.Id].AgeInDays(now)}d | {Holder(issue)}{findings.QuietMark(issue)}");
                foreach (var part in work.Now(issue))
                    output.Append($" | now: {part.Identifier} {part.Title}");
                if (work.Rounds.Verdicts.TryGetValue(issue.Id, out var verdict))
                    output.Append($" | review: {verdict}");
                if (inside.Of(issue) is { } held)
                    output.Append($" | inside: {held}");
                if (read.OpenBlockers[issue.Id].Distinct().Order(StringComparer.Ordinal).ToList() is { Count: > 0 } blockers)
                    output.Append($" | waits for: {string.Join(", ", blockers)}");
            }
        }

        Section("Open shoulds and nits",
            open.Where(issue => issue.HasLabel("should")).Select(issue => $"should {issue.Identifier} {details[issue.Id].AgeInDays(now)}d {issue.Title}{findings.ShouldMark(issue)}")
                .Concat(open.Where(issue => issue.HasLabel("nit")).Select(issue => $"nit {issue.Identifier} {issue.Title}")));
        Section("Waiting on the user, as recorded in Linear (not verified)",
            open.Where(issue => issue.HasLabel("HITL"))
                .Select(issue => $"HITL {issue.Identifier} {details[issue.Id].AgeInDays(now)}d {issue.Title} | {issue.State.Name} | {Holder(issue)}")
                .Concat(open.SelectMany(issue => ClickRequests.Of(issue.Identifier, details[issue.Id]))));
        return output.ToString();

        string Holder(MapIssue issue) =>
            $"recorded holder: {(issue.State.Type == "started" ? RecordedHolder(details[issue.Id]) : null) ?? "—"}";

        void Section(string heading, IEnumerable<string> lines)
        {
            output.AppendLine().Append(heading);
            foreach (var line in lines)
                output.AppendLine().Append($"  {line}");
        }
    }

    // A parent and its parts, a blocker and what it blocks, and a ticket and its open Reviews are one group.
    private static IEnumerable<IGrouping<string, MapIssue>> Groups(
        List<MapIssue> open, IReadOnlyList<MapRelation> relations, ILookup<string, MapIssue> reviews)
    {
        var links = relations.Where(relation => relation.Type == "blocks").Select(relation => (relation.From, relation.To))
            .Concat(open.Where(issue => issue.ParentId is not null).Select(issue => (From: issue.ParentId!, To: issue.Id)))
            .Concat(reviews.SelectMany(work => work.Select(review => (From: work.Key, To: review.Id))))
            .SelectMany(pair => new[] { pair, (From: pair.To, To: pair.From) }).ToLookup(pair => pair.From, pair => pair.To);
        var ids = open.Select(issue => issue.Id).ToHashSet();
        var groups = new Dictionary<string, string>();
        foreach (var issue in open)
        {
            var pending = new Stack<string>([issue.Id]);
            while (pending.TryPop(out var id))
            {
                if (ids.Contains(id) && groups.TryAdd(id, issue.Id))
                    foreach (var next in links[id])
                        pending.Push(next);
            }
        }
        return open.GroupBy(issue => groups[issue.Id]);
    }

    // The newest thread link, from the standard's `T3 · <role> · <model>` attachment or a one-line comment.
    // Two at the same instant name no single holder.
    internal static string? RecordedHolder(LinearWork.DetailsForIssue issue)
    {
        var links = issue.Attachments.Where(attachment => attachment.Title.StartsWith("T3 · ", StringComparison.Ordinal))
            .Select(attachment => (attachment.Created, Match: ThreadLink().Match(attachment.Url)))
            .Concat(issue.Comments.Where(comment => !comment.IsReply)
                .Select(comment => (comment.Created, Match: ThreadLink().Match(comment.Body.Trim()))))
            .Where(link => link.Match.Success).Select(link => (link.Created, Url: link.Match.Groups["url"].Value))
            .Distinct().OrderByDescending(link => link.Created).Take(2).ToList();
        return links.Count == 0 || (links.Count == 2 && links[0].Created == links[1].Created) ? null : links[0].Url;
    }

    // The URL bare, in angle brackets, after "T3 · <role> · <model>", or as that text's Markdown link.
    private const string Url = @"(?<url>t3-thread://[^\s<>()\[\]]+)";
    private const string Destination = "(?:" + Url + "|<" + Url + ">)";
    private const string Title = @"T3 · [^\s\[\]()<>]+ · [^\s\[\]()<>]+";

    [GeneratedRegex(@"\A(?:\[T3 · [^\[\]()\r\n]+ · [^\[\]()\r\n]+\]\(" + Destination + @"\)|(?:" + Title + @"[ \t]+)?" + Destination + @")\z")]
    private static partial Regex ThreadLink();
}
