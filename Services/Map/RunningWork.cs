namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

internal sealed class RunningWork
{
    private static readonly TimeSpan QuietLimit = TimeSpan.FromHours(2);

    private readonly ILookup<string?, MapIssue> _startedUnder;
    private readonly Dictionary<string, TimeSpan> _quiet = [];

    public RunningWork(LinearWork work, DateTimeOffset now)
    {
        Rounds = ReviewRounds.Of(work);
        var started = work.Issues.Where(issue => issue.State.Type == "started")
            .OrderBy(issue => work.Details[issue.Id].Created).ThenBy(issue => issue.Identifier, StringComparer.Ordinal).ToList();
        _startedUnder = started.ToLookup(issue => issue.ParentId);

        var children = work.Issues.Where(issue => issue.ParentId is not null && !issue.HasLabel("should") && !issue.HasLabel("nit"))
            .ToLookup(issue => issue.ParentId);
        foreach (var issue in started)
        {
            var parts = Rounds.Closed[issue.Id].Concat(children[issue.Id]);
            if (Rounds.Open.Contains(issue.Id) || parts.Any(part => part.IsOpen()))
                continue;

            var since = parts.Where(part => part.ClosedAt is not null)
                .Select(part => DateTimeOffset.Parse(part.ClosedAt!, System.Globalization.CultureInfo.InvariantCulture))
                .Append(work.Details[issue.Id].LastSign).Max();
            if (now - since >= QuietLimit)
                _quiet.Add(issue.Id, now - since);
        }
    }

    public ReviewRounds Rounds { get; }

    public IEnumerable<MapIssue> Now(MapIssue issue) =>
        _startedUnder[issue.Id].Concat(Rounds.Open[issue.Id].Where(review => review.State.Type == "started")).DistinctBy(part => part.Id);

    public bool IsQuiet(MapIssue issue) => _quiet.ContainsKey(issue.Id);

    public TimeSpan QuietFor(MapIssue issue) => _quiet[issue.Id];
}
