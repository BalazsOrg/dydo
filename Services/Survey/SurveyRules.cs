namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// The survey's finding rules over one Project read. Closed means a <c>completed</c>, <c>canceled</c> or
/// <c>duplicate</c> state; every other state type, backlog and triage included, is open. A blocker is a
/// <c>blocks</c> relation in the graph, so a linked issue's blockers outside the Project are not seen.
/// </summary>
internal static class SurveyRules
{
    private static readonly HashSet<string> ClosedTypes = ["completed", "canceled", "duplicate"];
    private static readonly HashSet<string> AutoOfferTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Feature", "Bug", "Review", "Enablement", "Prototype" };

    public static List<SurveyFinding> Find(LinearProjectRead read)
    {
        var graph = read.Graph;
        var byId = graph.Issues.Concat(graph.External).ToDictionary(issue => issue.Id);
        var blockers = graph.Relations.Where(relation => relation.Type == "blocks")
            .ToLookup(relation => relation.To, relation => byId[relation.From]);

        var unblocked = byId.Values
            .Where(issue => IsOpen(issue) && issue.Assignee is null && blockers[issue.Id].Any() && blockers[issue.Id].All(IsClosed))
            .ToList();
        var open = graph.Issues.Where(IsOpen).ToList();
        var offerable = open.Where(CanOffer).ToList();

        IEnumerable<SurveyFinding> findings =
        [
            .. unblocked.Select(issue => Finding("unblocked", issue, UnblockedReason(issue, graph, blockers[issue.Id]))),
            .. offerable.Where(issue => issue.State.Type == "unstarted" && issue.Assignee is null
                    && blockers[issue.Id].All(IsClosed) && !unblocked.Contains(issue))
                .Select(issue => Finding("pickable", issue, "unstarted, unassigned, no open blocker")),
            .. offerable.Where(issue => issue.State.Type == "backlog" && issue.Assignee is null && blockers[issue.Id].All(IsClosed))
                .Select(issue => Finding("uncontracted", issue, "Backlog, unassigned, no open blocker")),
            .. open.Where(issue => read.Priorities[issue.Id] == 0
                    && issue.Labels.Any(label => label.Name.Equals("Question", StringComparison.OrdinalIgnoreCase)))
                .Select(issue => Finding("question-no-priority", issue, "an open Question with no priority")),
        ];

        return [.. findings
            .OrderBy(finding => finding.Kind, StringComparer.Ordinal)
            .ThenBy(finding => KeyPrefix(finding.Key), StringComparer.Ordinal)
            .ThenBy(finding => KeyNumber(finding.Key))];
    }

    // A linked issue's blockers outside the Project are not in the graph, so its reason says so.
    private static string UnblockedReason(MapIssue issue, MapGraph graph, IEnumerable<MapIssue> blockers) =>
        (graph.Issues.Contains(issue) ? "every blocker is closed: " : "every blocker in the Project's graph is closed: ")
        + string.Join(", ", blockers.Select(blocker => blocker.Identifier).Distinct()
            .OrderBy(KeyPrefix, StringComparer.Ordinal).ThenBy(KeyNumber));

    private static SurveyFinding Finding(string kind, MapIssue issue, string reason) =>
        new(kind, issue.Identifier, issue.Title, reason);

    private static bool IsClosed(MapIssue issue) => ClosedTypes.Contains(issue.State.Type);

    internal static bool IsOpen(MapIssue issue) => !IsClosed(issue);

    private static bool CanOffer(MapIssue issue)
    {
        bool HasLabel(string name) =>
            issue.Labels.Any(label => label.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        var rootInquisition = issue.ParentId is null && HasLabel("Review") && HasLabel("Inquisition");
        return !rootInquisition && !HasLabel("nit") && issue.Labels.Any(label => AutoOfferTypes.Contains(label.Name));
    }

    private static string KeyPrefix(string key) => key[..(key.LastIndexOf('-') + 1)];

    private static int KeyNumber(string key) => int.TryParse(key[(key.LastIndexOf('-') + 1)..], out var number) ? number : 0;
}
