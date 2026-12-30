namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

/// <summary>
/// What runs on each ticket now, what its Reviews say, and which work has gone quiet (dydo 4.0.0 S19, S22, S24). The
/// survey board and the map both take what runs from here, so they cannot disagree; the rest is the board's alone, and
/// the map's read has not all it takes (DR 070 §12).
/// </summary>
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

        // Shoulds and nits wait by design and do not keep their parent active.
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

    /// <summary>The started sub-tickets of a ticket, and the started Reviews of it, wherever they sit.</summary>
    public IEnumerable<MapIssue> Now(MapIssue issue) =>
        _startedUnder[issue.Id].Concat(Rounds.Open[issue.Id].Where(review => review.State.Type == "started")).DistinctBy(part => part.Id);

    /// <summary>In progress, with no sign of life for two hours and no open part that answers for it.</summary>
    public bool IsQuiet(MapIssue issue) => _quiet.ContainsKey(issue.Id);

    public TimeSpan QuietFor(MapIssue issue) => _quiet[issue.Id];
}
