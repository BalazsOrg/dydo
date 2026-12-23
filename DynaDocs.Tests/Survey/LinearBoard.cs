namespace DynaDocs.Tests.Survey;

using System.Text.Json;
using DynaDocs.Tests.Map;
using static DynaDocs.Tests.Map.LinearJson;

/// <summary>
/// One Project as Linear holds it, answered through <see cref="FakeLinear"/> the way Linear answers
/// dydo's queries: each Project issue a node with its relations both ways, and issues outside the Project
/// only as their far ends or when asked for by id. Issue n is DYD-n, "Issue n", opened just after issue n-1
/// and changed just now, which is also when a closed one was closed. The board's read gets only what its
/// filter asks for: open issues, completed Reviews and spec documents; so does the map's.
/// </summary>
internal sealed class LinearBoard
{
    private readonly Dictionary<int, Item> _issues = [];
    private readonly List<(string Id, string Type, int From, int To)> _relations = [];
    private readonly List<(int Issue, string Json)> _attachments = [];
    private readonly List<(int Issue, string Json)> _comments = [];
    private readonly DateTimeOffset _today = DateTimeOffset.UtcNow.AddHours(-2);

    /// <summary>What the first read of a ticket's comments holds; the rest is a page of its own.</summary>
    public const int CommentsRead = 50;

    /// <summary>The Project's documents, by title.</summary>
    public List<string> Documents { get; } = [];

    /// <summary>Linear's type for the Project's status.</summary>
    public string Status { get; set; } = "started";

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

    /// <summary>A Review with this title, completed unless <paramref name="type"/> says otherwise.</summary>
    public LinearBoard Review(int number, string title, string type = "completed")
    {
        Add(number, type, labels: "Review");
        _issues[number] = _issues[number] with { Title = title };
        return this;
    }

    public LinearBoard Under(int parent, int number)
    {
        _issues[number] = _issues[number] with { Parent = parent };
        return this;
    }

    public LinearBoard Aged(int number, int days)
    {
        _issues[number] = _issues[number] with { DaysOld = days };
        return this;
    }

    /// <summary>Its last change was this many minutes ago.</summary>
    public LinearBoard Quiet(int number, int minutes)
    {
        _issues[number] = _issues[number] with { QuietMinutes = minutes };
        return this;
    }

    /// <summary>It was closed this many hours ago.</summary>
    public LinearBoard Closed(int number, int hours)
    {
        _issues[number] = _issues[number] with { ClosedHours = hours };
        return this;
    }

    public LinearBoard Blocks(int from, int to, string? id = null) => Relate("blocks", from, to, id);

    public LinearBoard Related(int from, int to) => Relate("related", from, to, null);

    /// <param name="minute">When it was written; a later minute is newer.</param>
    public LinearBoard Comment(int issue, string body, int minute = 0, bool reply = false)
    {
        _comments.Add((issue, $$"""{"createdAt":"{{At(minute)}}","body":{{JsonSerializer.Serialize(body)}},"parent":{{(reply ? """{"id":"c"}""" : "null")}}}"""));
        return this;
    }

    public LinearBoard Attach(int issue, string title, string url, int minute = 0)
    {
        _attachments.Add((issue, $$"""{"createdAt":"{{At(minute)}}","title":"{{title}}","url":"{{url}}"}"""));
        return this;
    }

    private string At(int minute) => _today.AddMinutes(minute).ToString("O");

    private LinearBoard Relate(string type, int from, int to, string? id)
    {
        _relations.Add((id ?? $"r-{type}-{from}-{to}", type, from, to));
        return this;
    }

    public void ServeOn(FakeLinear linear) => linear.Serve(Answer);

    public string Answer(LinearCall call)
    {
        if (call.Operation == "IssueCommentsPage")
            return $$"""{"data":{"issue":{"comments":{{Connection(string.Join(",", Of(_comments, int.Parse(call.Var("id")![3..], System.Globalization.CultureInfo.InvariantCulture)).Skip(CommentsRead)))}} } } }""";

        if (call.Operation == "LinkedIssues")
            return Linked(call.Query);

        var window = LinearQueries.AsksForTheMapWindow(call);
        if (call.Operation is "MapAncestors" or "MapLinkedIssues")
            return LinkedPage([.. Named(call.Query).Where(issue => !window || OnMap(issue)).Select(issue => NodeOf(issue, true)[1..^1])]);

        var board = call.Operation == "BoardIssues";
        var nodes = _issues.Values.Where(issue => issue.Project == InMap && (!board || OnBoard(issue)) && (!window || OnMap(issue)))
            .OrderBy(issue => issue.Number).Select(issue => NodeOf(issue, call.Operation != "ProjectIssues")).ToList();
        var page = call.Var("after") is { } cursor ? int.Parse(cursor[1..], System.Globalization.CultureInfo.InvariantCulture) : 0;
        var more = (page + 1) * PageSize < nodes.Count;
        var answer = IssuesPage(string.Join(",", nodes.Skip(page * PageSize).Take(PageSize)), more, more ? $"c{page + 1}" : null);
        return board ? answer.Replace("\"issues\":", ProjectFields() + "\"issues\":", StringComparison.Ordinal) : answer;
    }

    // Linear leaves archived issues out of a query that does not ask for them.
    private IEnumerable<Item> Named(string query) =>
        _issues.Values.Where(issue => !issue.Archived && query.Contains($"\"id-{issue.Number}\"", StringComparison.Ordinal));

    private string Linked(string query)
    {
        var nodes = Named(query)
            .Select(issue => $$"""{"id":"id-{{issue.Number}}","labels":{{Labels([.. issue.Labels.Split(',').Where(label => label == "Review")])}}}""");
        return $$"""{"data":{"issues":{{Connection(string.Join(",", nodes))}} } }""";
    }

    private string ProjectFields()
    {
        var specs = Documents.Where(title => title.StartsWith("Spec:", StringComparison.Ordinal))
            .Select(title => $$"""{"title":"{{title}}","url":"https://linear.app/x/document/spec"}""");
        return $$"""
            "status":{"type":"{{Status}}"},"documents":{"nodes":[{{string.Join(",", specs)}}]},
            """;
    }

    private static bool OnBoard(Item issue) =>
        issue.Type is not ("completed" or "canceled" or "duplicate")
        || (issue.Type == "completed" && issue.Labels.Split(',').Contains("Review"));

    private static bool OnMap(Item issue) =>
        issue.Type is not ("completed" or "canceled" or "duplicate") || issue.ClosedHours <= 72;

    private string Created(Item issue) => _today.AddDays(-issue.DaysOld).AddSeconds(issue.Number).ToString("O");

    private static IEnumerable<string> Of(List<(int Issue, string Json)> items, int issue) =>
        items.Where(item => item.Issue == issue).Select(item => item.Json);

    private string BoardFields(Item issue)
    {
        var comments = Of(_comments, issue.Number).ToList();
        return $$"""
            ,"updatedAt":"{{DateTimeOffset.UtcNow.AddMinutes(-issue.QuietMinutes):O}}","attachments":{{Connection(string.Join(",", Of(_attachments, issue.Number)))}},
            "comments":{{Connection(string.Join(",", comments.Take(CommentsRead)), more: comments.Count > CommentsRead, cursor: "k1")}}
            """;
    }

    private string NodeOf(Item issue, bool board) => Node(
        Json(issue, board) + (board ? BoardFields(issue) : ""),
        relations: Connection(string.Join(",", _relations.Where(r => r.From == issue.Number)
            .Select(r => Outgoing(r.Id, r.Type, FarEnd(r.To, board))))),
        inverseRelations: Connection(string.Join(",", _relations.Where(r => r.To == issue.Number)
            .Select(r => Incoming(r.Id, r.Type, FarEnd(r.From, board)))),
            more: Overflowing.Contains(issue.Number), cursor: Overflowing.Contains(issue.Number) ? "i1" : null));

    // The board and the map ask for a linked ticket's id alone; the digest reads it whole.
    private string FarEnd(int number, bool board) => board ? $"\"id\":\"id-{number}\"" : Json(_issues[number], board);

    private string Json(Item issue, bool board)
    {
        var json = Issue(
            issue.Number, issue.Type, issue.Project, issue.Assignee, parent: Parent(issue, board),
            labels: issue.Labels.Length == 0 ? Labels() : Labels(issue.Labels.Split(',')),
            priority: issue.Priority);
        json = json.Replace(Times, TimesOf(issue), StringComparison.Ordinal);
        if (issue.Title is { } title)
            json = json.Replace($"\"title\":\"Issue {issue.Number}\"", $"\"title\":\"{title}\"", StringComparison.Ordinal);
        return issue.Archived ? Archived(json) : json;
    }

    private string TimesOf(Item issue)
    {
        var closed = $"\"{DateTimeOffset.UtcNow.AddHours(-issue.ClosedHours):O}\"";
        return $$"""
            "createdAt":"{{Created(issue)}}","completedAt":{{(issue.Type == "completed" ? closed : "null")}},"canceledAt":{{(issue.Type is "canceled" or "duplicate" ? closed : "null")}}
            """;
    }

    // dydo asks for the five tickets above an issue, so Linear names no sixth.
    private string Parent(Item issue, bool board, int depth = 5)
    {
        if (issue.Parent is not { } parent || depth == 0)
            return "null";
        var above = _issues[parent];
        var labels = board ? $",\"state\":{State(above.Type)},\"labels\":{Labels(above.Labels.Split(','))},\"parent\":{Parent(above, board, depth - 1)}" : "";
        return $$"""{"id":"id-{{parent}}","identifier":"DYD-{{parent}}"{{labels}}}""";
    }

    private sealed record Item(
        int Number, string Type, string? Assignee, string Labels, int Priority, string Project, bool Archived)
    {
        public int? Parent { get; init; }

        public string? Title { get; init; }

        public int DaysOld { get; init; }

        public int QuietMinutes { get; init; }

        public int ClosedHours { get; init; }
    }
}
