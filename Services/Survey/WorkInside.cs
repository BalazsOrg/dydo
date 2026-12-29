namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// How far the work inside each open ticket is, over its sub-tickets at any depth, in the words and by the rule of the
/// map's bar (DR 070 §12): a ticket counts as in progress when something inside it is, whatever its own status.
/// </summary>
internal sealed class WorkInside
{
    private const string Closed = "closed";
    private const string InReview = "in review";
    private const string InProgress = "in progress";
    private const string NotStarted = "not started";

    private readonly LinearBoardRead _read;
    private readonly ILookup<string, MapIssue> _under;

    public WorkInside(LinearBoardRead read)
    {
        _read = read;
        _under = read.Work.Issues.Where(issue => issue.IsOpen())
            .SelectMany(issue => read.Work.Details[issue.Id].Ancestors.Select(above => (Above: above, Issue: issue)))
            .ToLookup(pair => pair.Above, pair => pair.Issue);
    }

    /// <summary>Such as <c>15 (12 closed, 3 in progress)</c>, or null for a ticket that holds none.</summary>
    public string? Of(MapIssue issue)
    {
        var counts = _under[issue.Id].CountBy(StageOf).ToDictionary();
        counts[Closed] = _under[issue.Id].Append(issue).Sum(one => _read.ClosedInside.GetValueOrDefault(one.Id));
        var said = new[] { Closed, InReview, InProgress, NotStarted }.Where(stage => counts.GetValueOrDefault(stage) > 0).ToList();
        return said.Count == 0 ? null : $"{counts.Values.Sum()} ({string.Join(", ", said.Select(stage => $"{counts[stage]} {stage}"))})";
    }

    private string StageOf(MapIssue issue)
    {
        var stages = _under[issue.Id].Append(issue).Select(OwnStage).ToHashSet();
        return new[] { InProgress, InReview }.FirstOrDefault(stages.Contains) ?? NotStarted;
    }

    private static string OwnStage(MapIssue issue)
    {
        if (issue.State.Type != "started")
            return NotStarted;
        return issue.State.Name.Contains("review", StringComparison.OrdinalIgnoreCase) ? InReview : InProgress;
    }
}
