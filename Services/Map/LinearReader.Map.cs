namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;

internal sealed partial class LinearReader
{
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
        var (closedInside, outside) = await InsideAsync(Text(project, "id"), shown, ct);
        var parents = work.Issues.Where(issue => shown.Contains(issue.Id)).ToDictionary(issue => issue.Id, issue => issue.ParentId);
        var closedAt = closedInside.Keys.CountBy(id => Above(id).First(parents.ContainsKey)).ToDictionary();

        var running = new RunningWork(work, outside, now);
        var issues = work.Issues.Where(issue => shown.Contains(issue.Id))
            .Select(issue => issue with { Now = NowOn(issue, running), ClosedInside = closedAt.GetValueOrDefault(issue.Id) }).ToList();
        var relations = work.Relations.Where(relation => shown.Contains(relation.From) || shown.Contains(relation.To)).ToList();
        var linked = relations.SelectMany(relation => new[] { relation.From, relation.To }).Except(shown).Except(outside.Select(issue => issue.Id)).ToHashSet();
        var external = outside.Concat((await IssuesByIdAsync("MapLinkedIssues", 100, linked, "...IssueFields", ct, $"or: [{MapWindow}]")).Select(ToIssue)).ToList();
        shown.UnionWith(external.Select(issue => issue.Id));
        var closedBlockers = await ClosedBlockersAsync([.. relations.Where(relation => !Above(relation.From).Contains(relation.To))], shown, ct);
        return new MapGraph(
            new MapGraphProject(Text(project, "id"), Text(project, "name"), Text(project, "url")),
            issues.ConvertAll(issue => issue with { ClosedBlockers = closedBlockers.GetValueOrDefault(issue.Id) }), external,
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

    private async Task<Dictionary<string, List<MapPart>>> ClosedBlockersAsync(List<MapRelation> relations, HashSet<string> shown, CancellationToken ct)
    {
        var blocking = relations.Where(relation => relation.Type == "blocks" && shown.Contains(relation.To) && !shown.Contains(relation.From)).ToList();
        var named = (await IssuesByIdAsync("MapClosedBlockers", 250, [.. blocking.Select(relation => relation.From)], "id identifier title", ct))
            .ToDictionary(node => Text(node, "id"), node => new MapPart(Text(node, "identifier"), Text(node, "title")));
        return blocking.Where(relation => named.ContainsKey(relation.From))
            .GroupBy(relation => relation.To, relation => named[relation.From])
            .ToDictionary(blocked => blocked.Key, blocked => blocked.OrderBy(blocker => blocker.Identifier, StringComparer.Ordinal).ToList());
    }

    private async Task<(Dictionary<string, string> Closed, List<MapIssue> Outside)> InsideAsync(
        string projectId, HashSet<string> shown, CancellationToken ct)
    {
        var found = new Dictionary<string, string>();
        var outside = new HashSet<string>();
        var closed = $$"""{ project: { id: { eq: "{{projectId}}" } } }, {{ClosedTickets}}""";
        var elsewhere = $$"""{ project: { id: { nin: ["{{projectId}}"] } } }, {{OpenTickets}}""";
        var children = $$"""{ or: [{ and: [{{closed}}] }, { and: [{{elsewhere}}] }] }""";
        for (var parents = shown; parents.Count > 0;)
        {
            var inside = new HashSet<string>();
            foreach (var asked in parents.Chunk(250))
            {
                var rows = await IssuesAsync("ClosedInside", 250, $$"""
                    {{children}}, { parent: { id: { in: [{{Quoted(asked)}}] } } }
                    """, "id parent { id } project { id }", ct);
                foreach (var issue in rows.Where(issue => !shown.Contains(Text(issue, "id"))))
                {
                    var id = Text(issue, "id");
                    if (ProjectOf(issue) != projectId)
                        outside.Add(id);
                    else if (found.TryAdd(id, Text(issue.GetProperty("parent"), "id")))
                        inside.Add(id);
                }
            }

            parents = inside;
            children = closed;
        }

        var parts = new List<MapIssue>();
        foreach (var batch in outside.Chunk(100))
            parts.AddRange((await IssuesByIdAsync("OutsideChildren", 100, [.. batch], "...IssueFields", ct)).Select(ToIssue));
        if (!outside.SetEquals(parts.Where(issue => issue.IsOpen() && issue.Project?.Id != projectId && issue.ParentId is { } parent && shown.Contains(parent))
            .Select(issue => issue.Id)))
            throw new IncompleteReadException("The open children outside the Project changed during the read.");
        return (found, parts);
    }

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

        var shown = new HashSet<string>();
        foreach (var start in kept)
        {
            for (var id = start; id is not null && known.TryGetValue(id, out var node) && shown.Add(id);)
                id = Ancestors(node).FirstOrDefault();
        }

        return [.. known.Where(pair => shown.Contains(pair.Key)).Select(pair => pair.Value)];
    }

    private async Task<List<JsonElement>> IssuesByIdAsync(
        string operation, int first, HashSet<string> ids, string fields, CancellationToken ct, string? filter = null)
    {
        if (ids.Count == 0)
            return [];

        var only = $$"""{ id: { in: [{{Quoted(ids)}}] } }""";
        return await IssuesAsync(operation, first, only + (filter is null ? "" : $", {{ {filter} }}"), fields, ct);
    }

    private static string Quoted(IEnumerable<string> ids) => string.Join(", ", ids.Select(id => $"\"{id}\""));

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
