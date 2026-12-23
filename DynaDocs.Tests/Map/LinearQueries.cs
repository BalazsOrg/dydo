namespace DynaDocs.Tests.Map;

/// <summary>
/// What each query dydo sends must select, for <see cref="FakeLinear"/>'s answers to be what Linear would
/// send it: every field the fake answers with and dydo reads, and every cursor and id bound to its
/// variable. A query missing any of them is refused, as Linear would leave the field out. An issue's
/// labels are read ten at a time and never followed (DR 063 §2), so their <c>first: 10</c> is required.
/// </summary>
internal static class LinearQueries
{
    private const string Issue = """
        id identifier title url archivedAt priority
        state { name type color } assignee { name } parent { id identifier }
        team { id key } project { id name } labels(first: 10) { nodes { name color } }
        """;

    private const string PageInfo = "pageInfo { hasNextPage endCursor }";

    private const string Comments = $"comments {{ nodes {{ createdAt body parent {{ id }} }} {PageInfo} }}";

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
              project(id: $projectId) { id name url issues(after: $after) { {{PageInfo}} nodes {
                {{Issue}}
                relations { {{PageInfo}} nodes { id type relatedIssue { {{Issue}} } } }
                inverseRelations { {{PageInfo}} nodes { id type issue { {{Issue}} } } } } } }
            }
            """,
        // The board asks Linear for open work and completed Reviews only (dydo 4.0.0 S21, S22).
        ["BoardIssues"] = $$"""
            query BoardIssues($projectId: String!, $after: String) {
              project(id: $projectId) { name status { type }
              documents(filter: { title: { startsWith: "Spec:" } }) { nodes { title url } }
              issues(after: $after, filter: { or: [
                { state: { type: { nin: ["completed", "canceled", "duplicate"] } } }
                { and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }
              ] }) { {{PageInfo}} nodes {
                {{Issue}} createdAt updatedAt
                parent { id identifier state { type } labels(first: 10) { nodes { name color } }
                  parent { id parent { id parent { id parent { id } } } } }
                attachments { nodes { createdAt title url } {{PageInfo}} } {{Comments}}
                relations { {{PageInfo}} nodes { id type relatedIssue { id } } }
                inverseRelations { {{PageInfo}} nodes { id type issue { id } } } } } }
            }
            """,
        ["LinkedIssues"] = $$"""
            query LinkedIssues($after: String) { issues(after: $after) { nodes { id labels(filter: { name: { eq: "Review" } }) { nodes { name } } } {{PageInfo}} } }
            """,
        ["IssueCommentsPage"] = $$"""
            query IssueCommentsPage($id: String!, $after: String) { issue(id: $id) { {{Comments.Replace("comments", "comments(after: $after)", StringComparison.Ordinal)}} } }
            """,
        ["IssueRelationsPage"] = $$"""
            query IssueRelationsPage($id: String!, $after: String, $invAfter: String) {
              issue(id: $id) {
                relations(after: $after) { {{PageInfo}} nodes { id type relatedIssue { {{Issue}} } } }
                inverseRelations(after: $invAfter) { {{PageInfo}} nodes { id type issue { {{Issue}} } } }
              }
            }
            """,
    };

    /// <summary>Why Linear would not answer <paramref name="call"/> as the fake does, or null.</summary>
    public static string? Refusal(LinearCall call)
    {
        if (!Required.TryGetValue(call.Operation, out var required))
            return $"unknown operation '{call.Operation}'";
        if (GraphQLShape.Missing(call.Query, required) is { } missing)
            return $"{call.Operation} lacks {missing}";
        return GraphQLShape.RequiredVariables(call.Query).FirstOrDefault(name => call.Var(name) is null) is { } unbound
            ? $"{call.Operation} sent no ${unbound}"
            : null;
    }
}
