namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;

internal sealed partial class LinearReader
{
    // What the map shows (dydo 4.0.0 S19, S21): open tickets, and those closed in the last 3 days by Linear's own
    // clock. Linear stamps a duplicate as canceled. One field in each `or` element, as BoardIssuesQuery explains.
    private const string MapWindow = """
        or: [
          { state: { type: { nin: ["completed", "canceled", "duplicate"] } } }
          { completedAt: { gte: "-P3D" } }
          { canceledAt: { gte: "-P3D" } }
        ]
        """;

    private const string MapIssuesQuery = $$"""
        query MapIssues($projectId: String!, $after: String) {
          project(id: $projectId) {
            id name url
            issues(first: 55, after: $after, filter: { {{MapWindow}} }) {
              pageInfo { hasNextPage endCursor }
              nodes { ...IssueFields {{LinkFields}} }
            }
          }
        }
        """ + IssueFields;

    /// <summary>
    /// A Project's open and just closed tickets with every closed ticket they sit under, their relations, and the
    /// open or just closed tickets those relations reach outside the Project.
    /// </summary>
    public async Task<MapGraph> GetGraphAsync(string projectId, CancellationToken ct)
    {
        JsonElement project = default;
        var nodes = new List<JsonElement>();
        await PageAsync(MapIssuesQuery, new() { ["projectId"] = projectId },
            data =>
            {
                project = Found(data, "project", $"Linear has no project {projectId}.");
                return project.GetProperty("issues");
            },
            nodes.Add, ct);
        nodes = await WithAncestorsAsync(Text(project, "id"), nodes, ct);

        var relations = new List<MapRelation>();
        foreach (var node in nodes)
            relations.AddRange(await RelationsAsync(node, ct));

        var issues = nodes.Select(ToIssue).ToList();
        var shown = issues.Select(issue => issue.Id).ToHashSet();
        var linked = relations.SelectMany(relation => new[] { relation.From, relation.To }).Where(id => !shown.Contains(id)).ToHashSet();
        var external = (await IssuesByIdAsync("MapLinkedIssues", 100, linked, "...IssueFields", ct, MapWindow)).Select(ToIssue).ToList();
        shown.UnionWith(external.Select(issue => issue.Id));
        return new MapGraph(
            new MapGraphProject(Text(project, "id"), Text(project, "name"), Text(project, "url")),
            issues, external,
            // A relation to a ticket the map leaves out goes with it.
            [.. relations.Where(relation => shown.Contains(relation.From) && shown.Contains(relation.To)).DistinctBy(relation => relation.Id)]);
    }

    // A ticket closed long ago stays while something under it is shown, or that work could not be reached (DYD-3248).
    // Most Projects need one more request, because each ticket names the five tickets above it.
    private async Task<List<JsonElement>> WithAncestorsAsync(string projectId, List<JsonElement> window, CancellationToken ct)
    {
        var known = window.Where(node => !IsArchived(node)).ToDictionary(node => Text(node, "id"));
        List<string> kept = [.. known.Keys];
        var asked = kept.ToHashSet();
        var next = known.Values.ToList();
        while (next.Count > 0)
        {
            var above = next.SelectMany(Ancestors).Where(asked.Add).ToHashSet();
            next = [.. (await IssuesByIdAsync("MapAncestors", 50, above, $"...IssueFields {LinkFields}", ct))
                .Where(node => Optional(node, "project") is { } project && Text(project, "id") == projectId)];
            foreach (var node in next)
                known.Add(Text(node, "id"), node);
        }

        // The tickets above one that is archived or in another Project are not reached through it.
        var shown = new HashSet<string>();
        foreach (var start in kept)
        {
            for (var id = start; id is not null && known.TryGetValue(id, out var node) && shown.Add(id);)
                id = Ancestors(node).FirstOrDefault();
        }

        return [.. known.Where(pair => shown.Contains(pair.Key)).Select(pair => pair.Value)];
    }

    /// <summary>The tickets with these ids that <paramref name="filter"/> lets through; Linear leaves archived ones out.</summary>
    private async Task<List<JsonElement>> IssuesByIdAsync(
        string operation, int first, HashSet<string> ids, string fields, CancellationToken ct, string? filter = null)
    {
        var found = new List<JsonElement>();
        if (ids.Count == 0)
            return found;

        var only = $$"""{ id: { in: [{{string.Join(", ", ids.Select(id => $"\"{id}\""))}}] } }""";
        var query = $$"""
            query {{operation}}($after: String) {
              issues(first: {{first}}, after: $after, filter: { and: [{{only}}{{(filter is null ? "" : $", {{ {filter} }}")}}] }) {
                nodes { {{fields}} }
                pageInfo { hasNextPage endCursor }
              }
            }
            """ + (fields.Contains("...IssueFields", StringComparison.Ordinal) ? IssueFields : "");
        await PageAsync(query, [], data => data.GetProperty("issues"), found.Add, ct);
        return found;
    }
}
