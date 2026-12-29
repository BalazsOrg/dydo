namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// How far the work inside each open ticket is, over its sub-tickets at any depth, in the words and by the rule of the
/// map's bar (DR 070 §12): a ticket counts as in progress when something inside it is, whatever its own status, closed ones
/// included, and as in review when nothing more than a review is open inside. <c>viewer/src/graph/inside.ts</c> has the same rule.
/// </summary>
internal sealed class WorkInside
{
    private const string Closed = "closed";
    private const string InReview = "in review";
    private const string InProgress = "in progress";
    private const string NotStarted = "not started";

    private readonly Dictionary<string, string> _own;
    private readonly ILookup<string, string> _under;

    public WorkInside(LinearBoardRead read)
    {
        var open = read.Work.Issues.Where(issue => issue.IsOpen()).ToDictionary(issue => issue.Id);
        _own = open.Values.ToDictionary(issue => issue.Id, OwnStage);
        foreach (var id in read.ClosedInside.Keys)
            _own.Add(id, Closed);
        _under = _own.Keys.SelectMany(id => Above(id).Select(above => (Above: above, Id: id))).ToLookup(pair => pair.Above, pair => pair.Id);

        IEnumerable<string> Above(string id)
        {
            for (var above = ParentOf(id); above is not null; above = ParentOf(above))
                yield return above;
        }

        string? ParentOf(string id) => read.ClosedInside.GetValueOrDefault(id) ?? open.GetValueOrDefault(id)?.ParentId;
    }

    /// <summary>Such as <c>15 (12 closed, 3 in progress)</c>, or null for a ticket that holds none.</summary>
    public string? Of(MapIssue issue)
    {
        var counts = _under[issue.Id].CountBy(StageOf).ToDictionary();
        var said = new[] { Closed, InReview, InProgress, NotStarted }.Where(counts.ContainsKey).ToList();
        return said.Count == 0 ? null : $"{counts.Values.Sum()} ({string.Join(", ", said.Select(stage => $"{counts[stage]} {stage}"))})";
    }

    private string StageOf(string id)
    {
        var stages = _under[id].Append(id).Select(one => _own[one]).ToHashSet();
        return new[] { InProgress, InReview }.FirstOrDefault(stages.Contains) ?? _own[id];
    }

    private static string OwnStage(MapIssue issue)
    {
        if (issue.State.Type != "started")
            return NotStarted;
        return issue.State.Name.Contains("review", StringComparison.OrdinalIgnoreCase) ? InReview : InProgress;
    }
}
