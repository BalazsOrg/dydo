namespace DynaDocs.Services.Survey;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map;

/// <summary>
/// The click requests a change's ticket records, one line each: a top-level comment that opens
/// <c>Click requested: &lt;PR URL&gt;</c>, ended by <c>Click withdrawn:</c> or <c>Click landed:</c> with the same URL.
/// It repeats the record: who wrote it, and whether the PR is safe to merge, stay unchecked.
/// </summary>
internal static partial class ClickRequests
{
    public static IEnumerable<string> Of(string key, LinearBoardRead.DetailsForIssue issue)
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

    [GeneratedRegex(@"\A\s*[*_]*click (requested|withdrawn|landed)\b[^\r\n]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Record();

    [GeneratedRegex(@"https://github\.com/[^/\s]+/[^/\s]+/pull/\d+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PullRequest();
}
