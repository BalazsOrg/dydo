namespace DynaDocs.Services.Map;

using System.Globalization;
using System.Text.Json;
using DynaDocs.Services.Map.Contract;

internal sealed partial class LinearReader
{
    // What the map shows (dydo 4.0.0 S19, S21): open tickets, and those closed in the last 3 days by Linear's own
    // clock. Linear stamps a duplicate as canceled.
    private const string MapWindow = $$"""{{OpenTickets}} { completedAt: { gte: "-P3D" } } { canceledAt: { gte: "-P3D" } }""";
    private static readonly TimeSpan Window = TimeSpan.FromDays(3);

    private const string MapIssuesQuery = $$"""
        query MapIssues($projectId: String!, $after: String) {
          project(id: $projectId) {
            id name url
            issues(first: 55, after: $after, filter: { or: [{{MapWindow}} {{CompletedReviews}}] }) {
              pageInfo { hasNextPage endCursor }
              nodes { {{WorkFields}} }
            }
          }
        }
        """ + IssueFields;

    /// <summary>
    /// A Project's open and just closed tickets with every closed ticket they sit under, their relations, and the
    /// open or just closed tickets those relations reach outside the Project. Each says what runs on it at
    /// <paramref name="now"/> and its latest Review verdict.
    /// </summary>
    public async Task<MapGraph> GetGraphAsync(string projectId, DateTimeOffset now, CancellationToken ct)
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
        // Older Reviews come for their verdicts alone; the map draws them no more than any other ticket closed long ago.
        var byAge = nodes.ToLookup(node => ToIssue(node) is { State.Type: "completed", ClosedAt: { } closed }
            && now - DateTimeOffset.Parse(closed, CultureInfo.InvariantCulture) > Window);
        var drawn = await WithAncestorsAsync(Text(project, "id"), [.. byAge[false]], ct);
        var shown = drawn.Select(node => Text(node, "id")).ToHashSet();
        var work = await ReadWorkAsync([.. drawn, .. byAge[true].Where(review => !shown.Contains(Text(review, "id")))], ct);

        var running = new RunningWork(work, now);
        var issues = work.Issues.Where(issue => shown.Contains(issue.Id)).Select(issue => issue with { Work = WorkOn(issue, running) }).ToList();
        var relations = work.Relations.Where(relation => shown.Contains(relation.From) || shown.Contains(relation.To)).ToList();
        var linked = relations.SelectMany(relation => new[] { relation.From, relation.To }).Except(work.Issues.Select(issue => issue.Id)).ToHashSet();
        var external = (await IssuesByIdAsync("MapLinkedIssues", 100, linked, "...IssueFields", ct, $"or: [{MapWindow}]")).Select(ToIssue).ToList();
        shown.UnionWith(external.Select(issue => issue.Id));
        return new MapGraph(
            new MapGraphProject(Text(project, "id"), Text(project, "name"), Text(project, "url")),
            issues, external,
            // A relation to a ticket the map leaves out goes with it.
            [.. relations.Where(relation => shown.Contains(relation.From) && shown.Contains(relation.To))]);
    }

    private static MapWork? WorkOn(MapIssue issue, RunningWork running)
    {
        var work = new MapWork(
            [.. running.Now(issue).Select(part => new MapPart(part.Identifier, part.Title))],
            running.Rounds.Verdicts.GetValueOrDefault(issue.Id),
            running.IsQuiet(issue));
        return work is { Now.Count: 0, Verdict: null, Quiet: false } ? null : work;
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
