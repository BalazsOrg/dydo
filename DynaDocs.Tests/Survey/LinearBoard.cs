namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;
using static DynaDocs.Tests.Map.LinearJson;

/// <summary>
/// One Project as Linear holds it, answered through <see cref="FakeLinear"/> the way Linear answers
/// dydo's queries: each Project issue a node with its relations both ways, issues outside the Project
/// only as their far ends, and the Project body as <c>content</c>. Issue n is DYD-n, "Issue n".
/// </summary>
internal sealed class LinearBoard
{
    private readonly Dictionary<int, Item> _issues = [];
    private readonly List<(string Id, string Type, int From, int To)> _relations = [];

    public string Body { get; set; } = "";

    /// <summary>Project issues per page; Linear's page holds 20.</summary>
    public int PageSize { get; set; } = 20;

    /// <summary>Project issues whose incoming relations go on past the first page, as Linear marks them.</summary>
    public HashSet<int> Overflowing { get; } = [];

    public LinearBoard Add(
        int number, string type = "unstarted", string? assignee = null, string labels = "Feature",
        int priority = 0, string project = InMap, bool archived = false)
    {
        // dydo reads labels(first: 10) and never pages them, so Linear never sends an eleventh (DR 063 §2).
        if (labels.Split(',').Length > 10)
            throw new ArgumentException("Linear sends at most the ten labels dydo asks for", nameof(labels));
        _issues[number] = new Item(number, type, assignee, labels, priority, project, archived);
        return this;
    }

    public LinearBoard Under(int parent, int number)
    {
        _issues[number] = _issues[number] with { Parent = parent };
        return this;
    }

    public LinearBoard Blocks(int from, int to, string? id = null) => Relate("blocks", from, to, id);

    public LinearBoard Related(int from, int to) => Relate("related", from, to, null);

    private LinearBoard Relate(string type, int from, int to, string? id)
    {
        _relations.Add((id ?? $"r-{type}-{from}-{to}", type, from, to));
        return this;
    }

    public void ServeOn(FakeLinear linear) => linear.Serve(Answer);

    public string Answer(LinearCall call)
    {
        if (call.Operation == "ProjectContent")
            return ProjectContent(Body);

        var nodes = _issues.Values.Where(issue => issue.Project == InMap).OrderBy(issue => issue.Number).Select(NodeOf).ToList();
        var page = call.Var("after") is { } cursor ? int.Parse(cursor[1..], System.Globalization.CultureInfo.InvariantCulture) : 0;
        var more = (page + 1) * PageSize < nodes.Count;
        return IssuesPage(string.Join(",", nodes.Skip(page * PageSize).Take(PageSize)), more, more ? $"c{page + 1}" : null);
    }

    private string NodeOf(Item issue) => Node(
        Json(issue),
        relations: Connection(string.Join(",", _relations.Where(r => r.From == issue.Number)
            .Select(r => Outgoing(r.Id, r.Type, Json(_issues[r.To]))))),
        inverseRelations: Connection(string.Join(",", _relations.Where(r => r.To == issue.Number)
            .Select(r => Incoming(r.Id, r.Type, Json(_issues[r.From])))),
            more: Overflowing.Contains(issue.Number), cursor: Overflowing.Contains(issue.Number) ? "i1" : null));

    private static string Json(Item issue)
    {
        var json = Issue(
            issue.Number, issue.Type, issue.Project, issue.Assignee,
            parent: issue.Parent is int n ? $$"""{"id":"id-{{n}}","identifier":"DYD-{{n}}"}""" : "null",
            labels: issue.Labels.Length == 0 ? Labels() : Labels(issue.Labels.Split(',')),
            priority: issue.Priority);
        return issue.Archived ? Archived(json) : json;
    }

    private sealed record Item(int Number, string Type, string? Assignee, string Labels, int Priority, string Project, bool Archived)
    {
        public int? Parent { get; init; }
    }
}
