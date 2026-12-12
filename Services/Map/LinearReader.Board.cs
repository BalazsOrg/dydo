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
        parent { labels(first: 10) { nodes { name color } pageInfo { hasNextPage endCursor } } }
        attachments(first: 10) { nodes { createdAt title url } pageInfo { hasNextPage endCursor } }
        comments(first: 10) { nodes { createdAt body parent { id } } pageInfo { hasNextPage endCursor } }
        """;

    public async Task<LinearBoardRead> ReadBoardAsync(string projectId, CancellationToken ct)
    {
        var details = new Dictionary<string, DetailsForIssue>();
        var (graph, _, _) = await ReadGraphAsync(projectId, ct, details);
        return new LinearBoardRead(graph, details);
    }

    private async Task ReadBoardDetailsAsync(MapGraph graph, List<JsonElement> nodes, List<Sighting> sightings,
        Dictionary<string, DetailsForIssue> details, CancellationToken ct)
    {
        var labels = graph.Issues.Concat(graph.External).ToDictionary(i => i.Id, i => i.Labels);
        var endpoints = nodes.Concat(sightings.Select(s => s.FarEnd)).DistinctBy(n => Text(n, "id"));
        foreach (var endpoint in endpoints)
        {
            if (labels.TryGetValue(Text(endpoint, "id"), out var list))
                await CompleteLabelsAsync(endpoint, list, ct);
        }

        foreach (var node in nodes)
        {
            List<MapLabel>? parentLabels = null;
            if (Optional(node, "parent") is { } parent && !labels.TryGetValue(Text(parent, "id"), out parentLabels))
            {
                parentLabels = Labels(parent);
                await CompleteLabelsAsync(parent, parentLabels, ct);
                labels.Add(Text(parent, "id"), parentLabels);
            }
            details[Text(node, "id")] = await ReadBoardIssueAsync(node, parentLabels, ct);
        }
    }

    private async Task CompleteLabelsAsync(JsonElement issue, List<MapLabel> labels, CancellationToken ct)
    {
        if (Optional(issue, "labels") is not { } page || Optional(page, "pageInfo") is null)
            throw new InvalidOperationException("Linear sent incomplete labels.");
        await CollectAsync(issue, "labels", "name color",
            node => labels.Add(new(Text(node, "name"), Text(node, "color"))), ct);
    }

    private async Task<DetailsForIssue> ReadBoardIssueAsync(
        JsonElement issue, IReadOnlyList<MapLabel>? parentLabels, CancellationToken ct)
    {
        var attachments = new List<Attachment>();
        var comments = new List<Comment>();
        await CollectAsync(issue, "attachments", "createdAt title url",
            node => attachments.Add(new(Created(node), Text(node, "title"), Text(node, "url"))), ct);
        await CollectAsync(issue, "comments", "createdAt body parent { id }",
            node => comments.Add(new(Created(node), Text(node, "body"), Optional(node, "parent") is not null)), ct);
        return new DetailsForIssue(Created(issue), attachments, comments, parentLabels);
    }

    private async Task CollectAsync(JsonElement issue, string name, string fields, Action<JsonElement> add, CancellationToken ct)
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

    private static DateTimeOffset Created(JsonElement node) =>
        node.GetProperty("createdAt").TryGetDateTimeOffset(out var value)
            ? value
            : throw new InvalidOperationException("Linear sent an invalid creation time.");
}
