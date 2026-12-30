namespace DynaDocs.Tests.Map;

using System.Text.Json;
using static LinearJson;

/// <summary>
/// One Project as Linear holds it, answered through <see cref="FakeLinear"/> the way Linear answers
/// dydo's queries: each Project issue a node with its relations both ways, and issues outside the Project
/// only by id, or as free tickets with a link. Issue n is DYD-n, "Issue n", opened just after issue n-1
/// and changed just now, which is also when a closed one was closed. Every read gets only what its filter
/// asks for.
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

    /// <summary>How many of the links into a ticket the survey's read of free tickets holds.</summary>
    public const int LinksRead = 10;

    /// <summary>The Project's documents, by title.</summary>
    public List<string> Documents { get; } = [];

    /// <summary>Linear's type for the Project's status.</summary>
    public string Status { get; set; } = "started";

    /// <summary>Project issues per page.</summary>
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

    public LinearBoard Due(int number, string day)
    {
        _issues[number] = _issues[number] with { Due = day };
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

    private static DateTimeOffset Changed(Item issue) => DateTimeOffset.UtcNow.AddMinutes(-issue.QuietMinutes);

    // A comment moves Linear's updatedAt, and leaves no trace in the ticket's history (read live on 2026-12-25).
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

    // What the map and the board count or name without showing it (DYD-5204).
    private IEnumerable<Item>? NotShown(LinearCall call) => call.Operation switch
    {
        "ClosedInside" => _issues.Values.Where(issue => !issue.Archived && issue.Project == InMap && !IsOpen(issue)
            && issue.Parent is { } parent && LinearQueries.AsksForClosedUnder(call, parent)),
        "BoardBlockers" => Named(call.Query).Where(IsOpen),
        "MapClosedBlockers" => Named(call.Query),
        _ => null,
    };

    private string Whole(IEnumerable<Item> issues, int links = int.MaxValue) =>
        LinkedPage([.. issues.Select(issue => NodeOf(issue, links).Trim()[1..^1])]);

    // Linear's hasRelatedRelations: a `related` link, or a `blocks` link with a closed end, in either direction.
    private bool HasRelated(Item issue) =>
        _relations.Exists(r => (r.From == issue.Number || r.To == issue.Number)
            && (r.Type == "related" || !IsOpen(_issues[r.From]) || !IsOpen(_issues[r.To])));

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

    // dydo asks for the five tickets above an issue, so Linear names no sixth.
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
