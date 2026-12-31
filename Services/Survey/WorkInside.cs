namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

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
        var open = read.Work.Issues.Where(issue => issue.IsOpen()).Concat(read.OutsideChildren).ToDictionary(issue => issue.Id);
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
        return issue.HasLabel("Review") || issue.State.Name.Contains("review", StringComparison.OrdinalIgnoreCase) ? InReview : InProgress;
    }
}
