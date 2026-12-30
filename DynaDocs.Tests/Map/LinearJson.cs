namespace DynaDocs.Tests.Map;

/// <summary>
/// Linear's GraphQL answers, in the shape dydo's queries select. Project "p-map" / "Map" on team DYD
/// is the Project under test; issue "n" is DYD-n, titled "Issue n".
/// </summary>
internal static class LinearJson
{
    public const string ProjectId = "4e6aa9da-f325-4b53-a318-deba4b1b4d26";
    public const string InMap = $$"""{"id":"{{ProjectId}}","name":"Map"}""";
    public const string InOther = """{"id":"p-other","name":"Other"}""";
    public const string NoProject = "null";

    /// <summary>When every <see cref="Issue"/> was opened; none says when it was closed.</summary>
    public const string Times = """
        "createdAt":"2026-12-01T09:00:00.000Z","completedAt":null,"canceledAt":null
        """;

    public static readonly IReadOnlyDictionary<string, string> States = new Dictionary<string, string>
    {
        ["triage"] = "Triage", ["backlog"] = "Backlog", ["unstarted"] = "Todo", ["started"] = "In Progress",
        ["completed"] = "Done", ["canceled"] = "Canceled", ["duplicate"] = "Duplicate",
    };

    public static string State(string type) => type switch
    {
        "FutureFeature" => """{"name":"FutureFeature","type":"backlog","color":"#5e6ad2"}""",
        "In Review" => """{"name":"In Review","type":"started","color":"#5e6ad2"}""",
        _ => $$"""{"name":"{{States[type]}}","type":"{{type}}","color":"#5e6ad2"}""",
    };

    public static string Issue(
        int number,
        string type = "unstarted",
        string project = InMap,
        string? assignee = null,
        string parent = "null",
        string? labels = null,
        int? priority = null) => $$"""
        "id":"id-{{number}}","identifier":"DYD-{{number}}","title":"Issue {{number}}","url":"https://linear.app/x/issue/DYD-{{number}}",
        "archivedAt":null,{{Times}},"dueDate":null,"state":{{State(type)}},"assignee":{{(assignee == null ? "null" : $$"""{"name":"{{assignee}}"}""")}},
        "parent":{{parent}},"team":{"id":"t-dyd","key":"DYD"},"project":{{project}}{{(labels == null ? "" : $",\"labels\":{labels}")}}{{(priority == null ? "" : $",\"priority\":{priority}")}}
        """;

    /// <summary>What an issue's <c>parent</c> says of the issue above it.</summary>
    public static string Parent(int number) =>
        $$"""{"id":"id-{{number}}","identifier":"DYD-{{number}}","state":{{State("started")}},"labels":{{Labels()}}}""";

    /// <summary>The same <see cref="Issue"/>, archived.</summary>
    public static string Archived(string issue) =>
        issue.Replace("\"archivedAt\":null", "\"archivedAt\":\"2026-09-01T00:00:00.000Z\"", StringComparison.Ordinal);

    /// <summary>An issue's <c>labels</c> connection, from label names.</summary>
    public static string Labels(params string[] names) =>
        $$"""{"nodes":[{{string.Join(",", names.Select(name => $$"""{"name":"{{name}}","color":"#BB87FC"}"""))}}]}""";

    public static string Connection(string nodes, bool more = false, string? cursor = null) => $$"""
        {"pageInfo":{"hasNextPage":{{(more ? "true" : "false")}},"endCursor":{{(cursor == null ? "null" : $"\"{cursor}\"")}}},"nodes":[{{nodes}}]}
        """;

    /// <summary>A <c>relations</c> node: the issue is the source, so a <c>blocks</c> one blocks <paramref name="farEnd"/>.</summary>
    public static string Outgoing(string relationId, string type, string farEnd) =>
        $$"""{"id":"{{relationId}}","type":"{{type}}","relatedIssue":{{{farEnd}}} }""";

    /// <summary>An <c>inverseRelations</c> node: <paramref name="farEnd"/> is the source.</summary>
    public static string Incoming(string relationId, string type, string farEnd) =>
        $$"""{"id":"{{relationId}}","type":"{{type}}","issue":{{{farEnd}}} }""";

    /// <param name="activity">Its <c>updatedAt</c>, attachments and comments; quiet since it was opened, with none, by default.</param>
    public static string Node(string issue, string? relations = null, string? inverseRelations = null, string? activity = null) => $$"""
        {{{issue}},{{activity ?? $"\"updatedAt\":\"2026-12-01T09:00:00.000Z\",\"attachments\":{Connection("")},\"comments\":{Connection("")}"}},
         "relations":{{relations ?? Connection("")}},"inverseRelations":{{inverseRelations ?? Connection("")}}}
        """;

    public static string IssuesPage(string nodes, bool more = false, string? cursor = null, string projectId = ProjectId) =>
        $$"""{"data":{"project":{"id":"{{projectId}}","name":"Map","url":"https://linear.app/x/project/map-25acbbb9a90b","issues":{{Connection(nodes, more, cursor)}} } } }""";

    /// <summary>The issues a query named by id.</summary>
    public static string LinkedPage(params string[] issues) =>
        $$"""{"data":{"issues":{{Connection(string.Join(",", issues.Select(issue => $"{{{issue}}}")))}} } }""";

    /// <summary>A further page of one of an issue's lists, such as <c>relations</c>.</summary>
    public static string MorePage(string list, string connection) => $$"""{"data":{"issue":{"{{list}}":{{connection}} } } }""";

    public const string NoProjectAnswer = """{"data":{"project":null}}""";

    public const string RejectedKey =
        """{"errors":[{"message":"Authentication required, not authenticated","extensions":{"type":"authentication error","userPresentableMessage":"You need to authenticate to access this operation."}}]}""";

    public const string RateLimited = """{"errors":[{"message":"Rate limit exceeded","extensions":{"code":"RATELIMITED"}}]}""";
}
