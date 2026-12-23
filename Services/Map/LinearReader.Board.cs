namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;
using static LinearBoardRead;

internal sealed partial class LinearReader
{
    // Linear does the filtering, so a Project's old closed work costs nothing to read. The completed Reviews
    // stay in, because they hold the verdicts. The inner `and` is needed: Linear reads two fields side by side
    // in an `or` element as alternatives, and on 2026-12-23 that sent every completed ticket.
    private const string BoardFilter = """
        , filter: { or: [
          { state: { type: { nin: ["completed", "canceled", "duplicate"] } } }
          { and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }
        ] }
        """;

    private const string AttachmentFields = "createdAt title url";
    private const string CommentFields = "createdAt body parent { id }";

    private const string BoardFields = $$"""
        createdAt
        parent { labels(first: 10) { nodes { name color } } }
        attachments(first: 10) { nodes { {{AttachmentFields}} } pageInfo { hasNextPage endCursor } }
        comments(first: 10) { nodes { {{CommentFields}} } pageInfo { hasNextPage endCursor } }
        """;

    private static readonly string BoardIssuesQuery = IssuesQuery("BoardIssues", BoardFilter, BoardFields);

    /// <summary>
    /// A Project's open work and its completed Reviews, with what the map's graph leaves out: when each
    /// ticket was opened, its attachments and comments, and its parent's labels. On 2026-12-23 a page cost
    /// 5,310 of Linear's 10k points, and a Project with 349 open tickets and 553 Reviews took 166 requests.
    /// </summary>
    public async Task<LinearBoardRead> ReadBoardAsync(string projectId, CancellationToken ct)
    {
        var (project, nodes, sightings) = await ReadIssuesAsync(BoardIssuesQuery, projectId, ct);
        var details = new Dictionary<string, DetailsForIssue>();
        foreach (var node in nodes)
        {
            var attachments = await CollectAsync(node, "attachments", "IssueAttachmentsPage", AttachmentFields,
                item => new Attachment(Created(item), Text(item, "title"), Text(item, "url")), ct);
            var comments = await CollectAsync(node, "comments", "IssueCommentsPage", CommentFields,
                item => new Comment(Created(item), Text(item, "body"), Optional(item, "parent") is not null), ct);
            details[Text(node, "id")] = new DetailsForIssue(Created(node), attachments, comments,
                Optional(node, "parent") is { } parent ? Labels(parent) : []);
        }

        return new LinearBoardRead(Normalize(project, nodes, sightings).Graph, details);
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
                {{name}}(first: 50, after: $after) {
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

    private static DateTimeOffset Created(JsonElement node) =>
        node.GetProperty("createdAt").TryGetDateTimeOffset(out var value)
            ? value
            : throw new InvalidOperationException("Linear sent an invalid creation time.");
}
