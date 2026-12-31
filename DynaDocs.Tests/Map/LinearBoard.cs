namespace DynaDocs.Tests.Map;

using System.Text.Json;
using static LinearJson;

internal sealed class LinearBoard
{
    private readonly Dictionary<int, Item> _issues = [];
    private readonly List<(string Id, string Type, int From, int To)> _relations = [];
    private readonly List<(int Issue, string Json)> _attachments = [];
    private readonly List<(int Issue, string Json)> _comments = [];
    private readonly DateTimeOffset _today = DateTimeOffset.UtcNow.AddHours(-2);

    public const int CommentsRead = 50;

    public const int LinksRead = 10;

    public List<string> Documents { get; } = [];

    public string Status { get; set; } = "started";

    public int PageSize { get; set; } = 20;

    public HashSet<int> Overflowing { get; } = [];

    public LinearBoard Add(
        int number, string type = "unstarted", string? assignee = null, string labels = "Feature",
        int priority = 0, string project = InMap, bool archived = false)
    {
        if (labels.Split(',').Length > 10)
            throw new ArgumentException("Linear sends at most the ten labels dydo asks for", nameof(labels));
        _issues[number] = new Item(number, type, assignee, labels, priority, project, archived);
        return this;
    }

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

    public LinearBoard Quiet(int number, int minutes)
    {
        _issues[number] = _issues[number] with { QuietMinutes = minutes };
        return this;
    }

    public LinearBoard Closed(int number, int hours)
    {
        _issues[number] = _issues[number] with { ClosedHours = hours };
        return this;
    }

    public LinearBoard Due(int number, string day)
    {
        _issues[number] = _issues[number] with { Due = day };
        return this;
    }

    public LinearBoard Blocks(int from, int to, string? id = null) => Relate("blocks", from, to, id);

    public LinearBoard Related(int from, int to) => Relate("related", from, to, null);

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

    private static DateTimeOffset Changed(Item issue) => DateTimeOffset.UtcNow.AddMinutes(-issue.QuietMinutes);

    private string Updated(Item issue) => Of(_comments, issue.Number)
        .Select(comment => JsonDocument.Parse(comment).RootElement.GetProperty("createdAt").GetDateTimeOffset())
        .Append(Changed(issue)).Max().ToString("O");

    private LinearBoard Relate(string type, int from, int to, string? id)
    {
        _relations.Add((id ?? $"r-{type}-{from}-{to}", type, from, to));
        return this;
    }

    public void ServeOn(FakeLinear linear)
    {
        linear.Serve(Answer);
        linear.Lookup = Answer;
    }

    public string Answer(LinearCall call)
    {
        if (call.Operation == "IssueCommentsPage")
            return $$"""{"data":{"issue":{"comments":{{Connection(string.Join(",", Of(_comments, int.Parse(call.Var("id")![3..], System.Globalization.CultureInfo.InvariantCulture)).Skip(CommentsRead)))}} } } }""";

        if (call.Operation == "LinkedIssues")
            return Linked(call.Query);

        var window = LinearQueries.AsksForTheMapWindow(call);
        if (call.Operation == "LastChanges")
            return LinkedPage([.. Named(call.Query).Select(issue => $$"""
                "id":"id-{{issue.Number}}","history":{"nodes":[{"updatedAt":"{{Changed(issue):O}}"}]}
                """)]);

        if (NotShown(call) is { } issues)
            return Whole(issues);

        if (call.Operation is "MapAncestors" or "MapLinkedIssues" or "LongLinkedIssues" or "SurveyLinkedIssues")
            return Whole(Named(call.Query).Where(issue => !window || OnMap(issue)));

        if (call.Operation == "FreeLinkedIssues")
            return Whole(_issues.Values.Where(issue => !issue.Archived && IsOpen(issue) && issue.Assignee is null && HasRelated(issue)), LinksRead);

        var board = call.Operation == "BoardIssues";
        var reviews = LinearQueries.AsksForCompletedReviews(call);
        var nodes = _issues.Values.Where(issue => issue.Project == InMap && (call.Operation != "ProjectIssues" || IsOpen(issue)) && (!board || window || OnBoard(issue)) && (!window || OnMap(issue) || (reviews && OnBoard(issue))))
            .OrderBy(issue => issue.Number).Select(issue => NodeOf(issue)).ToList();
        var page = call.Var("after") is { } cursor ? int.Parse(cursor[1..], System.Globalization.CultureInfo.InvariantCulture) : 0;
        var more = (page + 1) * PageSize < nodes.Count;
        var answer = IssuesPage(string.Join(",", nodes.Skip(page * PageSize).Take(PageSize)), more, more ? $"c{page + 1}" : null);
        return board ? answer.Replace("\"issues\":", ProjectFields() + "\"issues\":", StringComparison.Ordinal) : answer;
    }

    private IEnumerable<Item>? NotShown(LinearCall call) => call.Operation switch
    {
        "ClosedInside" => _issues.Values.Where(issue => !issue.Archived && issue.Parent is { } parent
            && (issue.Project == InMap ? !IsOpen(issue) && LinearQueries.AsksForClosedUnder(call, parent)
                : IsOpen(issue) && LinearQueries.AsksForOpenOutside(call, parent))),
        "OutsideChildren" => Named(call.Query),
        "BoardBlockers" => Named(call.Query).Where(IsOpen),
        "MapClosedBlockers" => Named(call.Query),
        _ => null,
    };

    private string Whole(IEnumerable<Item> issues, int links = int.MaxValue) =>
        LinkedPage([.. issues.Select(issue => NodeOf(issue, links).Trim()[1..^1])]);

    private bool HasRelated(Item issue) =>
        _relations.Exists(r => (r.From == issue.Number || r.To == issue.Number)
            && (r.Type == "related" || !IsOpen(_issues[r.From]) || !IsOpen(_issues[r.To])));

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

    private static bool IsOpen(Item issue) => issue.Type is not ("completed" or "canceled" or "duplicate");

    private static bool OnBoard(Item issue) =>
        IsOpen(issue)
        || (issue.Type == "completed" && issue.Labels.Split(',').Contains("Review"));

    private static bool OnMap(Item issue) =>
        IsOpen(issue) || issue.ClosedHours <= 72;

    private string Created(Item issue) => _today.AddDays(-issue.DaysOld).AddSeconds(issue.Number).ToString("O");

    private static IEnumerable<string> Of(List<(int Issue, string Json)> items, int issue) =>
        items.Where(item => item.Issue == issue).Select(item => item.Json);

    private string Activity(Item issue)
    {
        var comments = Of(_comments, issue.Number).ToList();
        return $$"""
            "updatedAt":"{{Updated(issue)}}","attachments":{{Connection(string.Join(",", Of(_attachments, issue.Number)))}},
            "comments":{{Connection(string.Join(",", comments.Take(CommentsRead)), more: comments.Count > CommentsRead, cursor: "k1")}}
            """;
    }

    private string NodeOf(Item issue, int links = int.MaxValue) => Node(
        Json(issue), activity: Activity(issue),
        relations: Connection(string.Join(",", _relations.Where(r => r.From == issue.Number)
            .Select(r => Outgoing(r.Id, r.Type, FarEnd(r.To))))),
        inverseRelations: Connection(string.Join(",", _relations.Where(r => r.To == issue.Number).Take(links)
            .Select(r => Incoming(r.Id, r.Type, FarEnd(r.From)))),
            more: Overflowing.Contains(issue.Number) || _relations.Count(r => r.To == issue.Number) > links, cursor: Overflowing.Contains(issue.Number) ? "i1" : null));

    private string FarEnd(int number) => $"\"id\":\"id-{number}\",\"project\":{_issues[number].Project}";

    private string Json(Item issue)
    {
        var json = Issue(
            issue.Number, issue.Type, issue.Project, issue.Assignee, parent: Parent(issue),
            labels: issue.Labels.Length == 0 ? Labels() : Labels(issue.Labels.Split(',')),
            priority: issue.Priority);
        json = json.Replace(Times, TimesOf(issue), StringComparison.Ordinal);
        if (issue.Due is { } day)
            json = json.Replace("\"dueDate\":null", $"\"dueDate\":\"{day}\"", StringComparison.Ordinal);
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

    private string Parent(Item issue, int depth = 5)
    {
        if (issue.Parent is not { } parent || depth == 0)
            return "null";
        if (!_issues.TryGetValue(parent, out var above))
            throw new InvalidOperationException($"DYD-{issue.Number} is under DYD-{parent}, which the board does not hold");
        var labels = $",\"state\":{State(above.Type)},\"labels\":{Labels(above.Labels.Split(','))},\"parent\":{Parent(above, depth - 1)}";
        return $$"""{"id":"id-{{parent}}","identifier":"DYD-{{parent}}","project":{{above.Project}}{{labels}}}""";
    }

    private sealed record Item(
        int Number, string Type, string? Assignee, string Labels, int Priority, string Project, bool Archived)
    {
        public int? Parent { get; init; }

        public string? Title { get; init; }

        public string? Due { get; init; }

        public int DaysOld { get; init; }

        public int QuietMinutes { get; init; }

        public int ClosedHours { get; init; }
    }
}
