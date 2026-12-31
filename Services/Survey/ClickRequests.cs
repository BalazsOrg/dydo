namespace DynaDocs.Services.Survey;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map;

internal static partial class ClickRequests
{
    public static IEnumerable<string> Of(string key, LinearWork.DetailsForIssue issue)
    {
        var records = issue.Comments.Where(comment => !comment.IsReply)
            .Select(comment => (comment.Created, Match: Record().Match(comment.Body))).Where(record => record.Match.Success)
            .Select(record => (record.Created, Event: record.Match.Groups[1].Value.ToLowerInvariant(), Urls: PullRequests(record.Match.Value)))
            .ToList();
        if (records.Any(record => record.Urls.Count != 1))
            yield return $"click unknown {key} (a click record does not name exactly one PR)";

        foreach (var pr in records.Where(record => record.Urls.Count == 1).GroupBy(record => record.Urls[0], StringComparer.OrdinalIgnoreCase))
        {
            var newest = pr.Where(record => record.Created == pr.Max(other => other.Created)).Select(record => record.Event).Distinct().ToList();
            if (newest.Count > 1)
                yield return $"click unknown {key} {pr.Key} (its newest click records conflict)";
            else if (newest[0] == "requested")
                yield return $"click requested {key} {pr.Key}";
        }
    }

    private static List<string> PullRequests(string line) =>
        [.. PullRequest().Matches(line).Select(match => match.Value).Distinct(StringComparer.OrdinalIgnoreCase)];

    // Without a colon the opening can warn of an incomplete record, but cannot name a PR.
    [GeneratedRegex(@"\A\s*[*_]*click (requested|withdrawn|landed)[*_]*(?::[^\r\n]*|(?=\s|$))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Record();

    [GeneratedRegex(@"https://github\.com/[\w.-]+/[\w.-]+/pull/[1-9][0-9]*(?=[)>\]]|[.,;:]?(?:\s|$)|[*_]+$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PullRequest();
}
