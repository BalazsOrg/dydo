namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// The survey's finding rules over one Project read. Closed means a <c>completed</c>, <c>canceled</c> or
/// <c>duplicate</c> state; every other state type, backlog and triage included, is open. Of a ticket outside the
/// Project, only the blockers in the Project are seen.
/// </summary>
internal static class SurveyRules
{
    private static readonly HashSet<string> AutoOfferTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Feature", "Bug", "Review", "Enablement", "Prototype" };

    public static List<string> Find(LinearProjectRead read)
    {
        var blockers = read.Blockers;
        var unblocked = read.Open.Concat(read.Outside)
            .Where(Scheduled)
            .Where(issue => issue.Assignee is null && blockers[issue.Id].Any() && blockers[issue.Id].All(IsClosed))
            .ToList();
        var offerable = read.Open.Where(Scheduled).Where(issue => CanOffer(issue, read)).ToList();

        IEnumerable<SurveyFinding> findings =
        [
            .. unblocked.Select(issue => Finding("unblocked", issue, UnblockedReason(read.Open.Contains(issue), blockers[issue.Id]))),
            .. offerable.Where(issue => issue.State.Type == "unstarted" && issue.Assignee is null
                    && blockers[issue.Id].All(IsClosed) && !unblocked.Contains(issue))
                .Select(issue => Finding("pickable", issue, "unstarted, unassigned, no open blocker")),
            .. offerable.Where(issue => issue.State.Type == "backlog" && issue.Assignee is null && blockers[issue.Id].All(IsClosed))
                .Select(issue => Finding("uncontracted", issue, "Backlog, unassigned, no open blocker")),
            .. read.Open.Where(issue => read.Priorities[issue.Id] == 0 && issue.HasLabel("Question") && !issue.HasLabel("AFK"))
                .Select(issue => Finding("question-no-priority", issue, "an open Question with no priority")),
        ];

        var lines = findings
            .OrderBy(finding => finding.Kind, StringComparer.Ordinal)
            .ThenBy(finding => KeyPrefix(finding.Key), StringComparer.Ordinal)
            .ThenBy(finding => KeyNumber(finding.Key)).Select(finding => finding.ToString()).ToList();
        var top = read.Open.Count(issue => issue.ParentId is null || !read.Parents[issue.ParentId].InProject);
        if (top > 12)
            lines.Add($"{top} tickets stand at the top of this Project. Only its outcomes belong there, a dozen at most: put the others below the outcome they serve.");
        return lines;
    }

    // A ticket outside the Project may have blockers the survey does not see, so its reason says so.
    private static string UnblockedReason(bool inProject, IEnumerable<MapIssue> blockers) =>
        (inProject ? "every blocker is closed: " : "every blocker in the Project's graph is closed: ")
        + string.Join(", ", blockers.Select(blocker => blocker.Identifier).Distinct()
            .OrderBy(KeyPrefix, StringComparer.Ordinal).ThenBy(KeyNumber));

    private static SurveyFinding Finding(string kind, MapIssue issue, string reason) =>
        new(kind, issue.Identifier, issue.Title, reason);

    private static bool IsClosed(MapIssue issue) => !issue.IsOpen();

    private static bool Scheduled(MapIssue issue) => !issue.State.Name.Equals("FutureFeature", StringComparison.OrdinalIgnoreCase);

    private static bool CanOffer(MapIssue issue, LinearProjectRead read)
    {
        var rootInquisition = issue.HasLabel("Review") && issue.HasLabel("Inquisition")
            && (issue.ParentId is null || !read.Parents[issue.ParentId].IsReview);
        return !rootInquisition && !issue.HasLabel("nit") && issue.Labels.Any(label => AutoOfferTypes.Contains(label.Name));
    }

    private static string KeyPrefix(string key) => key[..(key.LastIndexOf('-') + 1)];

    private static int KeyNumber(string key) => int.TryParse(key[(key.LastIndexOf('-') + 1)..], out var number) ? number : 0;
}
