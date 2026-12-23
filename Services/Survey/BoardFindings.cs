namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// What on the board asks for an officer's look (dydo 4.0.0 S23, S24): quiet work, shoulds left under a Done
/// parent, one thread holding two lanes, and a landed Project's leftover spec. A kind that names many tickets is
/// one line, and each of them is marked on its own row of the board.
/// </summary>
internal sealed class BoardFindings
{
    public const int DefaultShouldDays = 7;

    private const int Named = 5;
    private static readonly TimeSpan QuietLimit = TimeSpan.FromHours(2);

    private readonly LinearBoardRead _read;
    private readonly DateTimeOffset _now;
    private readonly List<MapIssue> _started;
    private readonly HashSet<string> _quiet;
    private readonly HashSet<string> _agedShoulds;
    private readonly int _shouldDays;

    public BoardFindings(LinearBoardRead read, ReviewRounds rounds, int shouldDays, DateTimeOffset now)
    {
        _read = read;
        _now = now;
        _shouldDays = shouldDays;
        var open = read.Issues.Where(SurveyRules.IsOpen).ToList();
        _started = [.. open.Where(issue => issue.State.Type == "started")];

        // A sub-ticket answers for itself. A top-level ticket answers only while no part of it is open; a should or
        // a nit under it waits by design, so it is no part.
        var parts = open.Where(issue => !SurveyBoard.HasLabel(issue, "should") && !SurveyBoard.HasLabel(issue, "nit"))
            .Select(issue => issue.ParentId).Concat(rounds.Open.Select(work => work.Key)).ToHashSet();
        _quiet = [.. _started.Where(issue => (issue.ParentId is not null || !parts.Contains(issue.Id)) && QuietFor(issue) >= QuietLimit)
            .Select(issue => issue.Id)];
        _agedShoulds = [.. open.Where(issue => SurveyBoard.HasLabel(issue, "should")
            && read.Details[issue.Id].Parent?.StateType == "completed" && now - read.Details[issue.Id].Created > TimeSpan.FromDays(shouldDays))
            .Select(issue => issue.Id)];
    }

    /// <summary>The mark on a quiet ticket's row, or nothing.</summary>
    public string QuietMark(MapIssue issue) => _quiet.Contains(issue.Id) ? $" | quiet {Span(QuietFor(issue))}" : "";

    /// <summary>The mark on a should past the threshold under a Done parent, or nothing.</summary>
    public string ShouldMark(MapIssue issue) => _agedShoulds.Contains(issue.Id) ? " | parent Done" : "";

    public IEnumerable<string> Lines()
    {
        var quiet = _started.Where(issue => _quiet.Contains(issue.Id)).OrderByDescending(QuietFor)
            .Select(issue => $"{issue.Identifier} {Span(QuietFor(issue))}").ToList();
        if (quiet.Count > 0)
            yield return $"liveness {quiet.Count} in progress and quiet for 2 hours or more: {Oldest(quiet)}. Each is marked \"quiet\" on its row.";

        var shoulds = _read.Issues.Where(issue => _agedShoulds.Contains(issue.Id)).OrderBy(issue => _read.Details[issue.Id].Created)
            .Select(issue => $"{issue.Identifier} {_read.Details[issue.Id].AgeInDays(_now)}d").ToList();
        if (shoulds.Count > 0)
            yield return $"old-should {shoulds.Count} open past {_shouldDays} days under a Done parent: {Oldest(shoulds)}. Each is marked \"parent Done\" below.";

        foreach (var (thread, keys) in SharedThreads())
            yield return $"shared-thread {thread} is the recorded holder of {string.Join(", ", keys)}, and none of them is part of another";

        if (_read.Project.StatusType == "completed")
            foreach (var spec in _read.Project.Specs)
                yield return $"spec-left {spec.Title} {spec.Url}: the Project is completed";
    }

    private TimeSpan QuietFor(MapIssue issue) => _now - _read.Details[issue.Id].LastSign;

    // Per thread, the topmost tickets it holds: a ticket inside another that the thread also holds is one lane with it.
    private IEnumerable<(string Thread, List<string> Keys)> SharedThreads()
    {
        var parents = _read.Issues.ToDictionary(issue => issue.Id, issue => issue.ParentId);
        return _started.Select(issue => (Issue: issue, Thread: SurveyBoard.RecordedHolder(_read.Details[issue.Id])))
            .Where(held => held.Thread is not null).GroupBy(held => held.Thread!, held => held.Issue)
            .Select(thread =>
            {
                var ids = thread.Select(issue => issue.Id).ToHashSet();
                return (thread.Key, thread.Where(issue => !Above(issue).Any(ids.Contains)).Select(issue => issue.Identifier).ToList());
            })
            .Where(shared => shared.Item2.Count > 1);

        IEnumerable<string> Above(MapIssue issue)
        {
            for (var id = issue.ParentId; id is not null; id = parents.GetValueOrDefault(id))
                yield return id;
        }
    }

    private static string Oldest(List<string> tickets) =>
        tickets.Count <= Named ? string.Join(", ", tickets) : $"oldest {string.Join(", ", tickets.Take(Named))}";

    private static string Span(TimeSpan quiet) => quiet.TotalHours < 48 ? $"{(int)quiet.TotalHours}h" : $"{quiet.Days}d";
}
