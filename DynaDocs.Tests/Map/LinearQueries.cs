namespace DynaDocs.Tests.Map;

using System.Text.RegularExpressions;

internal static partial class LinearQueries
{
    private const string Issue = """
        id identifier title url archivedAt priority createdAt completedAt canceledAt dueDate
        state { name type color } assignee { name } parent { id identifier }
        team { id key } project { id name } labels(first: 10) { nodes { name color } }
        """;

    private const string PageInfo = "pageInfo { hasNextPage endCursor }";

    private const string Comments = $"comments {{ nodes {{ createdAt body parent {{ id }} }} {PageInfo} }}";

    private const string Outgoing = $"nodes {{ id type relatedIssue {{ id }} }} {PageInfo}";

    private const string Incoming = $"nodes {{ id type issue {{ id }} }} {PageInfo}";

    private const string Blockers = $"inverseRelations {{ nodes {{ id type issue {{ id project {{ id }} }} }} {PageInfo} }}";

    private const string OpenTickets = """{ state: { type: { nin: ["completed", "canceled", "duplicate"] } } }""";

    private const string Links = $$"""
        parent { id parent { id parent { id parent { id parent { id } } } } }
        relations { {{Outgoing}} } inverseRelations { {{Incoming}} }
        """;

    private const string Work = $$"""
        {{Issue}} {{Links}}
        parent { state { type } labels(first: 10) { nodes { name color } } }
        attachments { nodes { createdAt title url } {{PageInfo}} } {{Comments}}
        """;

    private const string MapWindow =
        """{ state: { type: { nin: ["completed", "canceled", "duplicate"] } } } { completedAt: { gte: "-P3D" } } { canceledAt: { gte: "-P3D" } }""";

    private const string CompletedReviews =
        """{ and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }""";

    public static readonly IReadOnlyDictionary<string, string> Required = new Dictionary<string, string>
    {
        ["Teams"] = $$"""
            query Teams($after: String) { teams(after: $after) { nodes { id key name } {{PageInfo}} } }
            """,
        ["TeamProjects"] = $$"""
            query TeamProjects($teamId: String!, $after: String) {
              team(id: $teamId) { projects(after: $after) {
                nodes { id name url status { name type } targetDate completedAt canceledAt } {{PageInfo}} } }
            }
            """,
        ["ProjectIssues"] = $$"""
            query ProjectIssues($projectId: String!, $after: String) {
              project(id: $projectId) { id name issues(after: $after, filter: {{OpenTickets}}) { {{PageInfo}} nodes {
                {{Issue}} parent { project { id } labels(first: 10) { nodes { name color } } } {{Blockers}} } } }
            }
            """,
        ["FreeLinkedIssues"] = $$"""
            query FreeLinkedIssues($after: String) {
              issues(after: $after, filter: { and: [{{OpenTickets}}, { assignee: { null: true } }, { hasRelatedRelations: { eq: true } }] }) {
                nodes { id project { id } {{Blockers}} } {{PageInfo}} }
            }
            """,
        ["LongLinkedIssues"] = $$"""
            query LongLinkedIssues($after: String) { issues(after: $after) { nodes { id {{Blockers}} } {{PageInfo}} } }
            """,
        ["SurveyLinkedIssues"] = $$"""
            query SurveyLinkedIssues($after: String) { issues(after: $after) { nodes { {{Issue}} } {{PageInfo}} } }
            """,
        ["MapIssues"] = $$"""
            query MapIssues($projectId: String!, $after: String) {
              project(id: $projectId) { id name url issues(after: $after) { {{PageInfo}} nodes { {{Work}} } } }
            }
            """,
        ["MapAncestors"] = $$"""
            query MapAncestors($after: String) { issues(after: $after) { nodes { {{Work}} } {{PageInfo}} } }
            """,
        ["LastChanges"] = $$"""
            query LastChanges($after: String) { issues(after: $after) { nodes { id history(first: 1, orderBy: updatedAt) { nodes { updatedAt } } } {{PageInfo}} } }
            """,
        ["ClosedInside"] = $$"""
            query ClosedInside($after: String) { issues(after: $after) { nodes { id parent { id } project { id } } {{PageInfo}} } }
            """,
        ["OutsideChildren"] = $$"""
            query OutsideChildren($after: String) { issues(after: $after) { nodes { {{Issue}} } {{PageInfo}} } }
            """,
        ["BoardBlockers"] = $$"""
            query BoardBlockers($after: String) { issues(after: $after) { nodes { id identifier } {{PageInfo}} } }
            """,
        ["MapClosedBlockers"] = $$"""
            query MapClosedBlockers($after: String) { issues(after: $after) { nodes { id identifier title } {{PageInfo}} } }
            """,
        ["MapLinkedIssues"] = $$"""
            query MapLinkedIssues($after: String) { issues(after: $after) { nodes { {{Issue}} } {{PageInfo}} } }
            """,
        ["IssueOutgoingPage"] = $$"""
            query IssueOutgoingPage($id: String!, $after: String) { issue(id: $id) { relations(after: $after) { {{Outgoing}} } } }
            """,
        ["IssueIncomingPage"] = $$"""
            query IssueIncomingPage($id: String!, $after: String) { issue(id: $id) { inverseRelations(after: $after) { {{Incoming}} } } }
            """,
        ["BoardIssues"] = $$"""
            query BoardIssues($projectId: String!, $after: String) {
              project(id: $projectId) { id name status { type }
              documents(filter: { title: { startsWith: "Spec:" } }) { nodes { title url } }
              issues(after: $after, filter: { or: [
                {{MapWindow}}
                { and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }
              ] }) { {{PageInfo}} nodes { {{Work}} } } }
            }
            """,
        ["LinkedIssues"] = $$"""
            query LinkedIssues($after: String) { issues(after: $after) { nodes { id labels(filter: { name: { eq: "Review" } }) { nodes { name } } } {{PageInfo}} } }
            """,
        ["IssueCommentsPage"] = $$"""
            query IssueCommentsPage($id: String!, $after: String) { issue(id: $id) { {{Comments.Replace("comments", "comments(after: $after)", StringComparison.Ordinal)}} } }
            """,
    };

    public static bool AsksForTheMapWindow(LinearCall call) =>
        Flat(call.Query).Contains(Flat(MapWindow), StringComparison.Ordinal);

    public static bool AsksForCompletedReviews(LinearCall call) =>
        Flat(call.Query).Contains(Flat(CompletedReviews), StringComparison.Ordinal);

    public static bool AsksForClosedUnder(LinearCall call, int parent)
    {
        var query = Flat(call.Query);
        return query.Contains(Flat($$$"""{ project: { id: { eq: "{{{LinearJson.ProjectId}}}" } } }, { state: { type: { in: ["completed", "canceled", "duplicate"] } } }"""), StringComparison.Ordinal)
            && Ids(query, "{parent:{id:{in:[").Contains($"\"id-{parent}\"", StringComparison.Ordinal);
    }

    public static bool AsksForOpenOutside(LinearCall call, int parent)
    {
        var query = Flat(call.Query);
        return query.Contains(Flat($$"""{ and: [{ project: { id: { nin: ["{{LinearJson.ProjectId}}"] } } }, {{OpenTickets}}] }"""), StringComparison.Ordinal)
            && Ids(query, "{parent:{id:{in:[").Contains($"\"id-{parent}\"", StringComparison.Ordinal);
    }

    private static string Ids(string query, string opening) =>
        query.IndexOf(opening, StringComparison.Ordinal) is >= 0 and var at ? query[at..query.IndexOf(']', at)] : "";

    public static string? Refusal(LinearCall call)
    {
        if (!Required.TryGetValue(call.Operation, out var required))
            return $"unknown operation '{call.Operation}'";
        if (GraphQLShape.Missing(call.Query, required) is { } missing)
            return $"{call.Operation} lacks {missing}";
        if (Flat(call.Query).Contains("in:[]", StringComparison.Ordinal))
            return $"{call.Operation} filters on an empty list";
        return GraphQLShape.RequiredVariables(call.Query).FirstOrDefault(name => call.Var(name) is null) is { } unbound
            ? $"{call.Operation} sent no ${unbound}"
            : null;
    }

    private static string Flat(string query) => string.Concat(query.Where(c => c != ',' && !char.IsWhiteSpace(c)));
}
