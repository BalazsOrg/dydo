namespace DynaDocs.Tests.Map;

internal static class LinearJson
{
    public const string ProjectId = "4e6aa9da-f325-4b53-a318-deba4b1b4d26";
    public const string InMap = $$"""{"id":"{{ProjectId}}","name":"Map"}""";
    public const string InOther = """{"id":"p-other","name":"Other"}""";
    public const string NoProject = "null";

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

    public static string Parent(int number) =>
        $$"""{"id":"id-{{number}}","identifier":"DYD-{{number}}","state":{{State("started")}},"labels":{{Labels()}}}""";

    public static string Archived(string issue) =>
        issue.Replace("\"archivedAt\":null", "\"archivedAt\":\"2026-09-01T00:00:00.000Z\"", StringComparison.Ordinal);

    public static string Labels(params string[] names) =>
        $$"""{"nodes":[{{string.Join(",", names.Select(name => $$"""{"name":"{{name}}","color":"#BB87FC"}"""))}}]}""";

    public static string Connection(string nodes, bool more = false, string? cursor = null) => $$"""
        {"pageInfo":{"hasNextPage":{{(more ? "true" : "false")}},"endCursor":{{(cursor == null ? "null" : $"\"{cursor}\"")}}},"nodes":[{{nodes}}]}
        """;

    public static string Outgoing(string relationId, string type, string farEnd) =>
        $$"""{"id":"{{relationId}}","type":"{{type}}","relatedIssue":{{{farEnd}}} }""";

    public static string Incoming(string relationId, string type, string farEnd) =>
        $$"""{"id":"{{relationId}}","type":"{{type}}","issue":{{{farEnd}}} }""";

    public static string Node(string issue, string? relations = null, string? inverseRelations = null, string? activity = null) => $$"""
        {{{issue}},{{activity ?? $"\"updatedAt\":\"2026-12-01T09:00:00.000Z\",\"attachments\":{Connection("")},\"comments\":{Connection("")}"}},
         "relations":{{relations ?? Connection("")}},"inverseRelations":{{inverseRelations ?? Connection("")}}}
        """;

    public static string IssuesPage(string nodes, bool more = false, string? cursor = null, string projectId = ProjectId) =>
        $$"""{"data":{"project":{"id":"{{projectId}}","name":"Map","url":"https://linear.app/x/project/map-25acbbb9a90b","issues":{{Connection(nodes, more, cursor)}} } } }""";

    public static string LinkedPage(params string[] issues) =>
        $$"""{"data":{"issues":{{Connection(string.Join(",", issues.Select(issue => $"{{{issue}}}")))}} } }""";

    public static string MorePage(string list, string connection) => $$"""{"data":{"issue":{"{{list}}":{{connection}} } } }""";

    public const string NoProjectAnswer = """{"data":{"project":null}}""";

    public const string RejectedKey =
        """{"errors":[{"message":"Authentication required, not authenticated","extensions":{"type":"authentication error","userPresentableMessage":"You need to authenticate to access this operation."}}]}""";

    public const string RateLimited = """{"errors":[{"message":"Rate limit exceeded","extensions":{"code":"RATELIMITED"}}]}""";
}
