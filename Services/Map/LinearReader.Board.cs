namespace DynaDocs.Services.Map;

using System.Text.Json;
using static LinearBoardRead;

internal sealed partial class LinearReader
{
    private const string BoardFilter = """
        , filter: { or: [
          { state: { type: { nin: ["completed", "canceled", "duplicate"] } } }
          { state: { type: { eq: "completed" } }, labels: { some: { name: { eq: "Review" } } } }
        ] }
        """;

    private const string BoardFields = """
        createdAt
        attachments(first: 10) { nodes { createdAt title url } pageInfo { hasNextPage endCursor } }
        comments(first: 10) { nodes { createdAt body } pageInfo { hasNextPage endCursor } }
        """;

    public async Task<LinearBoardRead> ReadBoardAsync(string projectId, CancellationToken ct)
    {
        var details = new Dictionary<string, DetailsForIssue>();
        var (graph, _, _) = await ReadGraphAsync(projectId, ct, details);
        return new LinearBoardRead(graph, details);
    }

    private async Task<DetailsForIssue> ReadBoardIssueAsync(JsonElement issue, CancellationToken ct)
    {
        var attachments = new List<Attachment>();
        var comments = new List<Comment>();
        await CollectAsync("attachments", "createdAt title url",
            node => attachments.Add(new(Created(node), Text(node, "title"), Text(node, "url"))));
        await CollectAsync("comments", "createdAt body",
            node => comments.Add(new(Created(node), Text(node, "body"))));
        return new DetailsForIssue(Created(issue), attachments, comments);

        async Task CollectAsync(string name, string fields, Action<JsonElement> add)
        {
            var connection = issue.GetProperty(name);
            foreach (var node in connection.GetProperty("nodes").EnumerateArray())
                add(node);
            var (more, cursor) = PageState(connection);
            if (!more)
                return;

            var id = Text(issue, "id");
            var query = $$"""
                query BoardIssuePage($id: String!, $after: String) {
                  issue(id: $id) {
                    {{name}}(first: 50, after: $after) {
                      nodes { {{fields}} }
                      pageInfo { hasNextPage endCursor }
                    }
                  }
                }
                """;
            await PageAsync(query, new() { ["id"] = id, ["after"] = cursor },
                data => Found(data, "issue", $"Linear has no ticket {id}.").GetProperty(name), add, ct);
        }
    }

    private static DateTimeOffset Created(JsonElement node) =>
        node.GetProperty("createdAt").TryGetDateTimeOffset(out var value)
            ? value
            : throw new InvalidOperationException("Linear sent an invalid creation time.");
}
