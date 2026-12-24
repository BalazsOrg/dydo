namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

/// <summary>
/// What runs on each ticket now, what its Reviews say, and which work has gone quiet (dydo 4.0.0 S19, S22, S24). The
/// survey board and the map both take it from here, so they cannot disagree.
/// </summary>
internal sealed class RunningWork
{
    private static readonly TimeSpan QuietLimit = TimeSpan.FromHours(2);

    private readonly LinearWork _work;
    private readonly DateTimeOffset _now;
    private readonly ILookup<string?, MapIssue> _startedUnder;
    private readonly HashSet<string> _quiet;

    public RunningWork(LinearWork work, DateTimeOffset now)
    {
        _work = work;
        _now = now;
        Rounds = ReviewRounds.Of(work);
        var open = work.Issues.Where(issue => issue.IsOpen()).ToList();
        var started = open.Where(issue => issue.State.Type == "started")
            .OrderBy(issue => work.Details[issue.Id].Created).ThenBy(issue => issue.Identifier, StringComparer.Ordinal).ToList();
        _startedUnder = started.ToLookup(issue => issue.ParentId);

        // A sub-ticket answers for itself. A top-level ticket answers only while no part of it is open; a should or
        // a nit under it waits by design, so it is no part.
        var parts = open.Where(issue => !issue.HasLabel("should") && !issue.HasLabel("nit"))
            .Select(issue => issue.ParentId).Concat(Rounds.Open.Select(judged => judged.Key)).ToHashSet();
        _quiet = [.. started.Where(issue => (issue.ParentId is not null || !parts.Contains(issue.Id)) && QuietFor(issue) >= QuietLimit)
            .Select(issue => issue.Id)];
    }

    public ReviewRounds Rounds { get; }

    /// <summary>The started sub-tickets of a ticket, and the started Reviews of it, wherever they sit.</summary>
    public IEnumerable<MapIssue> Now(MapIssue issue) =>
        _startedUnder[issue.Id].Concat(Rounds.Open[issue.Id].Where(review => review.State.Type == "started")).DistinctBy(part => part.Id);

    /// <summary>In progress, with no sign of life for two hours and no open part that answers for it.</summary>
    public bool IsQuiet(MapIssue issue) => _quiet.Contains(issue.Id);

    public TimeSpan QuietFor(MapIssue issue) => _now - _work.Details[issue.Id].LastSign;
}
