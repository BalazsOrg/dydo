namespace DynaDocs.Services.Merge;

/// <summary>
/// The commits behind a merge, newest first, and how those the head builds on came into the target. A branch's own
/// commits are those reached from its head without crossing the target's first-parent line, so work that came with the
/// target, by a cut or a sync, is not its own, and the commits of a branch it is stacked on are.
/// </summary>
internal sealed class LandedHistory
{
    private readonly Dictionary<string, LoggedCommit> _bySha;
    private readonly HashSet<string> _line;
    private readonly Dictionary<string, string> _landings = [];

    /// <param name="commits">Every commit the pin or the head reaches, each before its parents.</param>
    /// <param name="branch">The PR's branch: what it landed before is its own too, though it went on from the target.</param>
    public LandedHistory(IReadOnlyList<LoggedCommit> commits, string pin, string head, string branch)
    {
        Commits = commits;
        _bySha = commits.ToDictionary(commit => commit.Sha);
        var line = Line(pin);
        _line = [.. line];
        InTarget = Reach([pin], []);
        foreach (var merge in Enumerable.Reverse(line))
        {
            foreach (var brought in Reach(_bySha[merge].Parents.Skip(1), _line, _landings))
                _landings.Add(brought, merge);
        }
        var inHead = Reach([head], []);
        var landed = line.Select(sha => _bySha[sha]).Where(merge => IsMergeOf(merge, branch) && inHead.Contains(merge.Parents[1])).Select(merge => merge.Parents[1]);
        Own = Reach([head, .. landed], _line);
    }

    public IReadOnlyList<LoggedCommit> Commits { get; }

    public IReadOnlySet<string> InTarget { get; }

    public IReadOnlySet<string> Own { get; }

    /// <summary>The merge on the target's first-parent line that brought the commit in; null for one on the line or not in the target.</summary>
    public string? LandingOf(string commit) => _landings.GetValueOrDefault(commit);

    /// <summary>What a revert of the commit takes out: the commit, and for a merge everything it brought into its first parent.</summary>
    public IReadOnlySet<string> TakenOutWith(string sha)
    {
        var parents = _bySha[sha].Parents;
        HashSet<string> taken = parents.Count > 1 ? Reach(parents.Skip(1), Reach(parents.Take(1), [])) : [];
        taken.Add(sha);
        return taken;
    }

    /// <summary>The commits, merges aside, that descend from the commit; oldest first.</summary>
    public IReadOnlyList<LoggedCommit> Since(string sha)
    {
        HashSet<string> later = [sha];
        return [.. Commits.Reverse().Where(commit => commit.Parents.Any(later.Contains) && later.Add(commit.Sha) && commit.Parents.Count == 1)];
    }

    public LoggedCommit this[string sha] => _bySha[sha];

    private List<string> Line(string pin)
    {
        var line = new List<string>();
        for (var sha = pin; sha != null; sha = _bySha[sha].Parents.FirstOrDefault())
            line.Add(sha);
        return line;
    }

    // Everything reachable from the starts, stopping at the barriers, which are left out.
    private HashSet<string> Reach(IEnumerable<string> starts, HashSet<string> barrier, Dictionary<string, string>? landed = null)
    {
        var reached = new HashSet<string>();
        var open = new Stack<string>(starts);
        while (open.TryPop(out var sha))
        {
            if (barrier.Contains(sha) || landed?.ContainsKey(sha) == true || !reached.Add(sha))
                continue;
            foreach (var parent in _bySha[sha].Parents)
                open.Push(parent);
        }
        return reached;
    }

    // The subject dydo merge and GitHub give a merge. An owner holds no slash, a branch may.
    private static bool IsMergeOf(LoggedCommit merge, string branch) => merge.Parents.Count > 1
        && merge.Subject.StartsWith("Merge pull request #", StringComparison.Ordinal) && merge.Subject.Split('/', 2) is [_, var name] && name == branch;
}
