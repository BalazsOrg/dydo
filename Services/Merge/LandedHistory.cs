namespace DynaDocs.Services.Merge;

internal sealed class LandedHistory
{
    private readonly Dictionary<string, LoggedCommit> _bySha;
    private readonly HashSet<string> _line;
    private readonly Dictionary<string, string> _landings = [];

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

    public string? LandingOf(string commit) => _landings.GetValueOrDefault(commit);

    public IReadOnlySet<string> TakenOutWith(string sha)
    {
        var parents = _bySha[sha].Parents;
        HashSet<string> taken = parents.Count > 1 ? Reach(parents.Skip(1), Reach(parents.Take(1), [])) : [];
        taken.Add(sha);
        return taken;
    }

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

    private static bool IsMergeOf(LoggedCommit merge, string branch) => merge.Parents.Count > 1
        && merge.Subject.StartsWith("Merge pull request #", StringComparison.Ordinal) && merge.Subject.Split('/', 2) is [_, var name] && name == branch;
}
