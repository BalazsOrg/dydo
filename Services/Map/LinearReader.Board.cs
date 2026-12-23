namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;
using static LinearBoardRead;

internal sealed partial class LinearReader
{
    private const string AttachmentFields = "createdAt title url";
    private const string CommentFields = "createdAt body parent { id }";
    private const string RelationFields = "id type relatedIssue { id }";
    private const string InverseRelationFields = "id type issue { id }";

    // Linear does the filtering, so a Project's old closed work costs nothing to read. The completed Reviews
    // stay in, because they hold the verdicts. The inner `and` is needed: Linear reads two fields side by side
    // in an `or` element as alternatives, and on 2026-12-23 that sent every completed ticket.
    //
    // A page stays under Linear's 10k points. On 2026-12-23 an issue cost about 30, plus 2.6 for each relation
    // asked for; comments cost nothing. A relation's far end is only its id, or a page would hold 20 issues.
    private const string BoardIssuesQuery = $$"""
        query BoardIssues($projectId: String!, $after: String) {
          project(id: $projectId) {
            name status { type }
            documents(first: 10, filter: { title: { startsWith: "Spec:" } }) { nodes { title url } }
            issues(first: 55, after: $after, filter: { or: [
              { state: { type: { nin: ["completed", "canceled", "duplicate"] } } }
              { and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }
            ] }) {
              pageInfo { hasNextPage endCursor }
              nodes {
                ...IssueFields
                createdAt updatedAt
                parent { state { type } labels(first: 10) { nodes { name color } } }
                attachments(first: 10) { nodes { {{AttachmentFields}} } pageInfo { hasNextPage endCursor } }
                comments(first: 50) { nodes { {{CommentFields}} } pageInfo { hasNextPage endCursor } }
                relations(first: 25) { nodes { {{RelationFields}} } pageInfo { hasNextPage endCursor } }
                inverseRelations(first: 25) { nodes { {{InverseRelationFields}} } pageInfo { hasNextPage endCursor } }
              }
            }
          }
        }
        """ + IssueFields;

    /// <summary>
    /// A Project's open tickets and its completed Reviews, with when each was opened and last changed, its
    /// attachments, comments and relations, and its parent's state and labels.
    /// </summary>
    public async Task<LinearBoardRead> ReadBoardAsync(string projectId, CancellationToken ct)
    {
        JsonElement project = default;
        var nodes = new List<JsonElement>();
        await PageAsync(BoardIssuesQuery, new() { ["projectId"] = projectId },
            data =>
            {
                project = Found(data, "project", $"Linear has no project {projectId}.");
                return project.GetProperty("issues");
            },
            nodes.Add, ct);

        var relations = new List<MapRelation>();
        var details = new Dictionary<string, DetailsForIssue>();
        nodes.RemoveAll(IsArchived);
        foreach (var node in nodes)
        {
            var id = Text(node, "id");
            relations.AddRange(await CollectAsync(node, "relations", "IssueOutgoingPage", RelationFields,
                item => new MapRelation(Text(item, "id"), Text(item, "type"), id, Text(item.GetProperty("relatedIssue"), "id")), ct));
            relations.AddRange(await CollectAsync(node, "inverseRelations", "IssueIncomingPage", InverseRelationFields,
                item => new MapRelation(Text(item, "id"), Text(item, "type"), Text(item.GetProperty("issue"), "id"), id), ct));
            var attachments = await CollectAsync(node, "attachments", "IssueAttachmentsPage", AttachmentFields,
                item => new Attachment(When(item, "createdAt"), Text(item, "title"), Text(item, "url")), ct);
            var comments = await CollectAsync(node, "comments", "IssueCommentsPage", CommentFields,
                item => new Comment(When(item, "createdAt"), Text(item, "body"), Optional(item, "parent") is not null), ct);
            details[id] = new DetailsForIssue(When(node, "createdAt"), When(node, "updatedAt"), attachments, comments,
                Optional(node, "parent") is { } parent ? new(Text(parent.GetProperty("state"), "type"), Labels(parent)) : null);
        }

        var specs = project.GetProperty("documents").GetProperty("nodes").EnumerateArray()
            .Select(document => new Document(Text(document, "title"), Text(document, "url"))).ToList();
        return new LinearBoardRead(
            new(Text(project, "name"), Text(project.GetProperty("status"), "type"), specs),
            [.. nodes.Select(ToIssue)],
            // Both ends of a relation inside the Project send it.
            [.. relations.Where(relation => relation.Type is "blocks" or "related").DistinctBy(relation => relation.Id)],
            details);
    }

    // The issue's own page of a connection, then the rest of it when it overflows.
    private async Task<List<T>> CollectAsync<T>(
        JsonElement issue, string name, string operation, string fields, Func<JsonElement, T> read, CancellationToken ct)
    {
        var connection = issue.GetProperty(name);
        var items = connection.GetProperty("nodes").EnumerateArray().Select(read).ToList();
        var (more, cursor) = PageState(connection);
        if (!more)
            return items;

        var id = Text(issue, "id");
        var query = $$"""
            query {{operation}}($id: String!, $after: String) {
              issue(id: $id) {
                {{name}}(first: 100, after: $after) {
                  nodes { {{fields}} }
                  pageInfo { hasNextPage endCursor }
                }
              }
            }
            """;
        await PageAsync(query, new() { ["id"] = id, ["after"] = cursor },
            data => Found(data, "issue", $"Linear has no ticket {id}.").GetProperty(name),
            node => items.Add(read(node)), ct);
        return items;
    }

    private static DateTimeOffset When(JsonElement node, string name) =>
        node.GetProperty(name).TryGetDateTimeOffset(out var value)
            ? value
            : throw new InvalidOperationException($"Linear sent an invalid {name}.");
}
