namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;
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
        labels(first: 10) { pageInfo { hasNextPage endCursor } }
        attachments(first: 10) { nodes { createdAt title url } pageInfo { hasNextPage endCursor } }
        comments(first: 10) { nodes { createdAt body parent { id } } pageInfo { hasNextPage endCursor } }
        """;

    public async Task<LinearBoardRead> ReadBoardAsync(string projectId, CancellationToken ct)
    {
        var details = new Dictionary<string, DetailsForIssue>();
        var (graph, _, _) = await ReadGraphAsync(projectId, ct, details);
        foreach (var issue in graph.Issues)
            issue.Labels.AddRange(details[issue.Id].ExtraLabels);
        return new LinearBoardRead(graph, details);
    }

    private async Task<DetailsForIssue> ReadBoardIssueAsync(JsonElement issue, CancellationToken ct)
    {
        var attachments = new List<Attachment>();
        var comments = new List<Comment>();
        var extraLabels = new List<MapLabel>();
        await CollectAsync("attachments", "createdAt title url",
            node => attachments.Add(new(Created(node), Text(node, "title"), Text(node, "url"))));
        await CollectAsync("comments", "createdAt body parent { id }",
            node => comments.Add(new(Created(node), Text(node, "body"), Optional(node, "parent") is not null)));
        if (Optional(issue, "labels") is { } labels && labels.TryGetProperty("pageInfo", out _))
            await CollectAsync("labels", "name color",
                node => extraLabels.Add(new(Text(node, "name"), Text(node, "color"))));
        return new DetailsForIssue(Created(issue), attachments, comments, extraLabels);

        async Task CollectAsync(string name, string fields, Action<JsonElement> add)
        {
            var connection = issue.GetProperty(name);
            if (name != "labels")
                foreach (var node in connection.GetProperty("nodes").EnumerateArray())
                    add(node);
            var cursors = new HashSet<string>();
            var (more, cursor) = PageState(connection, cursors);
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
                data => Found(data, "issue", $"Linear has no ticket {id}.").GetProperty(name), add, ct, cursors);
        }
    }

    private static DateTimeOffset Created(JsonElement node) =>
        node.GetProperty("createdAt").TryGetDateTimeOffset(out var value)
            ? value
            : throw new InvalidOperationException("Linear sent an invalid creation time.");
}
