namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// How far the work inside each open ticket is, over its sub-tickets at any depth, in the words and by the rule of the
/// map's bar (DR 070 §12): a ticket counts as in progress when something inside it is, whatever its own status.
/// </summary>
internal sealed class WorkInside
{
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
        var closed = _under[issue.Id].Append(issue).Sum(one => _read.ClosedInside.GetValueOrDefault(one.Id));
        var open = _under[issue.Id].ToLookup(StageOf);
        var counts = new[] { (Name: "closed", Count: closed), ("in review", open["in review"].Count()), ("in progress", open["in progress"].Count()), ("not started", open["not started"].Count()) };
        var total = counts.Sum(count => count.Count);
        return total == 0 ? null : $"{total} ({string.Join(", ", counts.Where(count => count.Count > 0).Select(count => $"{count.Count} {count.Name}"))})";
    }

    private string StageOf(MapIssue issue)
    {
        var stages = _under[issue.Id].Append(issue).Select(OwnStage).ToHashSet();
        return stages.Contains("in progress") ? "in progress" : stages.Contains("in review") ? "in review" : "not started";
    }

    private static string OwnStage(MapIssue issue) =>
        issue.State.Type != "started" ? "not started"
        : issue.State.Name.Contains("review", StringComparison.OrdinalIgnoreCase) ? "in review" : "in progress";
}
