namespace DynaDocs.Services.Survey;

using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// What on the board asks for an officer's look (dydo 4.0.0 S23, S24): quiet work, shoulds left under a Done
/// parent, one thread recorded on two lanes, and a landed Project's leftover spec.
/// </summary>
internal sealed class BoardFindings
{
    public const int DefaultShouldDays = 7;

    private const int Named = 5;

    private readonly LinearBoardRead.ProjectOnBoard _project;
    private readonly RunningWork _work;
    private readonly IReadOnlyDictionary<string, LinearWork.DetailsForIssue> _details;
    private readonly DateTimeOffset _now;
    private readonly List<MapIssue> _open;
    private readonly HashSet<string> _agedShoulds;
    private readonly int _shouldDays;

    public BoardFindings(LinearBoardRead read, RunningWork work, int shouldDays, DateTimeOffset now)
    {
        _project = read.Project;
        _work = work;
        _details = read.Work.Details;
        _now = now;
        _shouldDays = shouldDays;
        _open = [.. read.Work.Issues.Where(issue => issue.IsOpen())];
        _agedShoulds = [.. _open.Where(issue => issue.HasLabel("should")
            && _details[issue.Id].Parent?.StateType == "completed" && now - _details[issue.Id].Created > TimeSpan.FromDays(shouldDays))
            .Select(issue => issue.Id)];
    }

    /// <summary>The mark on a quiet ticket's row, or nothing.</summary>
    public string QuietMark(MapIssue issue) => _work.IsQuiet(issue) ? $" | quiet {Span(_work.QuietFor(issue))}" : "";

    /// <summary>The mark on a should past the threshold under a Done parent, or nothing.</summary>
    public string ShouldMark(MapIssue issue) => _agedShoulds.Contains(issue.Id) ? " | parent Done" : "";

    public IEnumerable<string> Lines()
    {
        var quiet = _open.Where(_work.IsQuiet).OrderByDescending(_work.QuietFor)
            .Select(issue => $"{issue.Identifier} {Span(_work.QuietFor(issue))}").ToList();
        if (quiet.Count > 0)
            yield return $"liveness {quiet.Count} in progress and quiet for 2 hours or more: {Oldest(quiet)}. Each is marked \"quiet\" on its row.";

        var shoulds = _open.Where(issue => _agedShoulds.Contains(issue.Id)).OrderBy(issue => _details[issue.Id].Created)
            .Select(issue => $"{issue.Identifier} {_details[issue.Id].AgeInDays(_now)}d").ToList();
        if (shoulds.Count > 0)
            yield return $"old-should {shoulds.Count} open past {_shouldDays} days under a Done parent: {Oldest(shoulds)}. Each is marked \"parent Done\" below.";

        foreach (var (thread, keys) in SharedThreads())
            yield return $"shared-thread {thread} is recorded on {string.Join(", ", keys)}, and none of them is part of another";

        if (_project.StatusType == "completed")
            foreach (var spec in _project.Specs)
                yield return $"spec-left {spec.Title} {spec.Url}: the Project is completed";
    }

    // Per thread, the innermost open tickets its link is recorded on. A ticket and its parts are one lane, and each
    // lane has its own innermost ticket, so two of them are two tickets of which neither is part of the other.
    private IEnumerable<(string Thread, List<string> Keys)> SharedThreads() =>
        _open.Select(issue => (Issue: issue, Thread: SurveyBoard.RecordedHolder(_details[issue.Id])))
            .Where(held => held.Thread is not null).GroupBy(held => held.Thread!, held => held.Issue)
            .Select(thread =>
            {
                var above = thread.SelectMany(issue => _details[issue.Id].Ancestors).ToHashSet();
                return (thread.Key, thread.Where(issue => !above.Contains(issue.Id)).Select(issue => issue.Identifier).ToList());
            })
            .Where(shared => shared.Item2.Count > 1);

    private static string Oldest(List<string> tickets) =>
        tickets.Count <= Named ? string.Join(", ", tickets) : $"oldest {string.Join(", ", tickets.Take(Named))}";

    private static string Span(TimeSpan quiet) => quiet.TotalHours < 48 ? $"{(int)quiet.TotalHours}h" : $"{quiet.Days}d";
}
