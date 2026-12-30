namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;

internal sealed partial class LinearReader
{
    // What the map shows (dydo 4.0.0 S19, S21): open tickets, and those closed in the last 3 days by Linear's own
    // clock. Linear stamps a duplicate as canceled.
    private const string MapWindow = $$"""{{OpenTickets}} { completedAt: { gte: "-P3D" } } { canceledAt: { gte: "-P3D" } }""";

    private const string MapIssuesQuery = $$"""
        query MapIssues($projectId: String!, $after: String) {
          project(id: $projectId) {
            id name url
            issues(first: 55, after: $after, filter: { or: [{{MapWindow}}] }) {
              pageInfo { hasNextPage endCursor }
              nodes { {{WorkFields}} }
            }
          }
        }
        """ + IssueFields;

    /// <summary>
    /// A Project's open and just closed tickets with every closed ticket they sit under, their relations, and the
    /// open or just closed tickets those relations reach outside the Project. Each says what runs on it at
    /// <paramref name="now"/>.
    /// </summary>
    public Task<MapGraph> GetGraphAsync(string projectId, DateTimeOffset now, CancellationToken ct) =>
        ReadConsistentlyAsync(() => ReadGraphOnceAsync(projectId, now, ct));

    private async Task<MapGraph> ReadGraphOnceAsync(string projectId, DateTimeOffset now, CancellationToken ct)
    {
        JsonElement project = default;
        var nodes = new List<JsonElement>();
        await PageAsync(MapIssuesQuery, new() { ["projectId"] = projectId },
            data =>
            {
                project = Found(data, "project", $"Linear has no project {projectId}.");
                return project.GetProperty("issues");
            },
            UniqueTickets(nodes.Add), ct);
        var drawn = await WithAncestorsAsync(Text(project, "id"), nodes, ct);
        var shown = drawn.Select(node => Text(node, "id")).ToHashSet();
        var parts = new WorkParts();
        await AddWorkAsync(parts, drawn, ct);
        var work = await CompleteAsync(parts, ct);
        var closedInside = await ClosedInsideAsync(Text(project, "id"), shown, ct);
        var parents = work.Issues.Where(issue => shown.Contains(issue.Id)).ToDictionary(issue => issue.Id, issue => issue.ParentId);
        // A closed ticket the map leaves out counts at the nearest drawn one above it.
        var closedAt = closedInside.Keys.CountBy(id => Above(id).First(parents.ContainsKey)).ToDictionary();

        var running = new RunningWork(work, now);
        var issues = work.Issues.Where(issue => shown.Contains(issue.Id))
            .Select(issue => issue with { Now = NowOn(issue, running), ClosedInside = closedAt.GetValueOrDefault(issue.Id) }).ToList();
        var relations = work.Relations.Where(relation => shown.Contains(relation.From) || shown.Contains(relation.To)).ToList();
        var linked = relations.SelectMany(relation => new[] { relation.From, relation.To }).Except(work.Issues.Select(issue => issue.Id)).ToHashSet();
        var external = (await IssuesByIdAsync("MapLinkedIssues", 100, linked, "...IssueFields", ct, $"or: [{MapWindow}]")).Select(ToIssue).ToList();
        shown.UnionWith(external.Select(issue => issue.Id));
        // What a ticket holds is in its count already, and no line is drawn to it either.
        var closedBlockers = await ClosedBlockersAsync([.. relations.Where(relation => !Above(relation.From).Contains(relation.To))], shown, ct);
        return new MapGraph(
            new MapGraphProject(Text(project, "id"), Text(project, "name"), Text(project, "url")),
            issues.ConvertAll(issue => issue with { ClosedBlockers = closedBlockers.GetValueOrDefault(issue.Id) }), external,
            // A relation to a ticket the map leaves out goes with it.
            [.. relations.Where(relation => shown.Contains(relation.From) && shown.Contains(relation.To))]);

        IEnumerable<string> Above(string id)
        {
            for (var above = ParentOf(id); above is not null; above = ParentOf(above))
                yield return above;
        }

        string? ParentOf(string id) => closedInside.GetValueOrDefault(id) ?? parents.GetValueOrDefault(id);
    }

    private static List<MapPart>? NowOn(MapIssue issue, RunningWork running) =>
        running.Now(issue).Select(part => new MapPart(part.Identifier, part.Title)).ToList() is { Count: > 0 } now ? now : null;

    // The blockers of the drawn tickets that are not drawn themselves, by the ticket they blocked. Every open one is drawn, so
    // these are closed; Linear leaves archived ones out.
    private async Task<Dictionary<string, List<MapPart>>> ClosedBlockersAsync(List<MapRelation> relations, HashSet<string> shown, CancellationToken ct)
    {
        var blocking = relations.Where(relation => relation.Type == "blocks" && shown.Contains(relation.To) && !shown.Contains(relation.From)).ToList();
        var named = (await IssuesByIdAsync("MapClosedBlockers", 250, [.. blocking.Select(relation => relation.From)], "id identifier title", ct))
            .ToDictionary(node => Text(node, "id"), node => new MapPart(Text(node, "identifier"), Text(node, "title")));
        return blocking.Where(relation => named.ContainsKey(relation.From))
            .GroupBy(relation => relation.To, relation => named[relation.From])
            .ToDictionary(blocked => blocked.Key, blocked => blocked.OrderBy(blocker => blocker.Identifier, StringComparer.Ordinal).ToList());
    }

    // The closed tickets under the shown ones, at any depth, that are not shown, each with its parent: the map and the board
    // say how far a ticket is (DR 070 §12) and show none of them, so they ask for their ids alone, a step down at a time.
    // A step costs a request, and the tickets closed long ago at the top level of a big Project are not asked for.
    private async Task<Dictionary<string, string>> ClosedInsideAsync(string projectId, HashSet<string> shown, CancellationToken ct)
    {
        var found = new Dictionary<string, string>();
        for (var parents = shown; parents.Count > 0;)
        {
            var inside = new HashSet<string>();
            foreach (var asked in parents.Chunk(250))
            {
                var closed = await IssuesAsync("ClosedInside", 250, $$"""
                    { project: { id: { eq: "{{projectId}}" } } }, {{ClosedTickets}}, { parent: { id: { in: [{{Quoted(asked)}}] } } }
                    """, "id parent { id }", ct);
                foreach (var issue in closed.Where(issue => !shown.Contains(Text(issue, "id")) && !found.ContainsKey(Text(issue, "id"))))
                {
                    found.Add(Text(issue, "id"), Text(issue.GetProperty("parent"), "id"));
                    inside.Add(Text(issue, "id"));
                }
            }

            parents = inside;
        }

        return found;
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
            next = [.. (await IssuesByIdAsync("MapAncestors", 50, above, WorkFields, ct))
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
        if (ids.Count == 0)
            return [];

        var only = $$"""{ id: { in: [{{Quoted(ids)}}] } }""";
        return await IssuesAsync(operation, first, only + (filter is null ? "" : $", {{ {filter} }}"), fields, ct);
    }

    private static string Quoted(IEnumerable<string> ids) => string.Join(", ", ids.Select(id => $"\"{id}\""));

    /// <summary>The tickets that every one of <paramref name="filters"/> lets through.</summary>
    private async Task<List<JsonElement>> IssuesAsync(string operation, int first, string filters, string fields, CancellationToken ct)
    {
        var found = new List<JsonElement>();
        var query = $$"""
            query {{operation}}($after: String) {
              issues(first: {{first}}, after: $after, filter: { and: [{{filters}}] }) {
                nodes { {{fields}} }
                pageInfo { hasNextPage endCursor }
              }
            }
            """ + (fields.Contains("...IssueFields", StringComparison.Ordinal) ? IssueFields : "");
        await PageAsync(query, [], data => data.GetProperty("issues"), UniqueTickets(found.Add), ct);
        return found;
    }
}
