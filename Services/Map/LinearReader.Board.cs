namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;
using static LinearWork;

internal sealed partial class LinearReader
{
    private const string AttachmentFields = "createdAt title url";
    private const string CommentFields = "createdAt body parent { id }";
    private const string RelationFields = "id type relatedIssue { id }";
    private const string InverseRelationFields = "id type issue { id }";

    private const string LinkFields = $$"""
        parent { parent { id parent { id parent { id parent { id } } } } }
        relations(first: 25) { nodes { {{RelationFields}} } pageInfo { hasNextPage endCursor } }
        inverseRelations(first: 25) { nodes { {{InverseRelationFields}} } pageInfo { hasNextPage endCursor } }
        """;

    // QUIRK(Linear): one request may cost 10,000 points at most, and a full page of these issues costs nearly 9,000.
    private const string WorkFields = $$"""
        ...IssueFields
        {{LinkFields}}
        parent { state { type } labels(first: 10) { nodes { name color } } }
        attachments(first: 10) { nodes { {{AttachmentFields}} } pageInfo { hasNextPage endCursor } }
        comments(first: 50) { nodes { {{CommentFields}} } pageInfo { hasNextPage endCursor } }
        """;

    // QUIRK(Linear): it reads two fields side by side in an or element as alternatives, so the inner and is needed.
    private const string OpenTickets = """{ state: { type: { nin: ["completed", "canceled", "duplicate"] } } }""";
    private const string ClosedTickets = """{ state: { type: { in: ["completed", "canceled", "duplicate"] } } }""";
    private const string CompletedReviews =
        """{ and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }""";

    private const string BoardIssuesQuery = $$"""
        query BoardIssues($projectId: String!, $after: String) {
          project(id: $projectId) {
            id name status { type }
            documents(first: 10, filter: { title: { startsWith: "Spec:" } }) { nodes { title url } }
            issues(first: 55, after: $after, filter: { or: [{{MapWindow}} {{CompletedReviews}}] }) {
              pageInfo { hasNextPage endCursor }
              nodes { {{WorkFields}} }
            }
          }
        }
        """ + IssueFields;

    public Task<LinearBoardRead> ReadBoardAsync(string projectId, CancellationToken ct) =>
        ReadConsistentlyAsync(() => ReadBoardOnceAsync(projectId, ct));

    private async Task<LinearBoardRead> ReadBoardOnceAsync(string projectId, CancellationToken ct)
    {
        JsonElement project = default;
        var nodes = new List<JsonElement>();
        await PageAsync(BoardIssuesQuery, new() { ["projectId"] = projectId },
            data =>
            {
                project = Found(data, "project", $"Linear has no project {projectId}.");
                return project.GetProperty("issues");
            },
            UniqueTickets(nodes.Add), ct);

        var specs = project.GetProperty("documents").GetProperty("nodes").EnumerateArray()
            .Select(document => new LinearBoardRead.Document(Text(document, "title"), Text(document, "url"))).ToList();
        var work = await ReadWorkAsync(nodes, ct);
        var open = work.Issues.Where(issue => issue.IsOpen()).Select(issue => issue.Id).ToHashSet();
        var (closed, outside) = await InsideAsync(Text(project, "id"), open, ct);
        return new LinearBoardRead(
            new(Text(project, "name"), Text(project.GetProperty("status"), "type"), specs),
            work, closed, outside, await OpenBlockersAsync(work, open, ct));
    }

    private async Task<ILookup<string, string>> OpenBlockersAsync(LinearWork work, HashSet<string> open, CancellationToken ct)
    {
        var blocking = work.Relations.Where(relation => relation.Type == "blocks" && open.Contains(relation.To)).ToList();
        var keys = work.Issues.Where(issue => issue.IsOpen()).ToDictionary(issue => issue.Id, issue => issue.Identifier);
        var unknown = blocking.Select(relation => relation.From).Except(work.Issues.Select(issue => issue.Id)).ToHashSet();
        foreach (var node in await IssuesByIdAsync("BoardBlockers", 250, unknown, "id identifier", ct, $"and: [{OpenTickets}]"))
            keys.Add(Text(node, "id"), Text(node, "identifier"));
        return blocking.Where(relation => keys.ContainsKey(relation.From)).ToLookup(relation => relation.To, relation => keys[relation.From]);
    }

    private async Task<LinearWork> ReadWorkAsync(List<JsonElement> nodes, CancellationToken ct)
    {
        var parts = new WorkParts();
        await AddWorkAsync(parts, nodes, ct);
        foreach (var (id, changed) in await LastChangesAsync(parts.Issues, ct))
            parts.Details[id] = parts.Details[id] with { Changed = changed };
        return await CompleteAsync(parts, ct);
    }

    private async Task AddWorkAsync(WorkParts parts, List<JsonElement> nodes, CancellationToken ct)
    {
        foreach (var node in nodes.Where(node => !IsArchived(node)))
        {
            parts.Issues.Add(ToIssue(node));
            parts.Relations.AddRange(await RelationsAsync(node, ct));
            var attachments = await CollectAsync(node, "attachments", "IssueAttachmentsPage", AttachmentFields,
                item => new Attachment(When(item, "createdAt"), Text(item, "title"), Text(item, "url")), ct);
            var comments = await CollectAsync(node, "comments", "IssueCommentsPage", CommentFields,
                item => new Comment(When(item, "createdAt"), Text(item, "body"), Optional(item, "parent") is not null), ct);
            parts.Details[Text(node, "id")] = new DetailsForIssue(When(node, "createdAt"), When(node, "createdAt"), attachments, comments,
                Optional(node, "parent") is { } parent ? new(Text(parent.GetProperty("state"), "type"), Labels(parent)) : null,
                [.. Ancestors(node)]);
        }
    }

    private async Task<LinearWork> CompleteAsync(WorkParts parts, CancellationToken ct)
    {
        var (issues, relations, details) = parts;
        var (archived, reviews) = await ReadLinkedAsync(issues, relations, ct);
        return new LinearWork(
            issues,
            [.. relations.Where(relation => !archived.Contains(relation.From) && !archived.Contains(relation.To))
                .DistinctBy(relation => relation.Id)],
            details, reviews);
    }

    private async Task<List<(string Id, DateTimeOffset Changed)>> LastChangesAsync(List<MapIssue> issues, CancellationToken ct)
    {
        var started = issues.Where(issue => issue.State.Type == "started").Select(issue => issue.Id).ToHashSet();
        var read = await IssuesByIdAsync("LastChanges", 50, started, "id history(first: 1, orderBy: updatedAt) { nodes { updatedAt } }", ct);
        if (!started.SetEquals(read.Select(node => Text(node, "id"))))
            throw new IncompleteReadException("The history lookup did not return the same started tickets.");
        return [.. read.SelectMany(node => node.GetProperty("history").GetProperty("nodes").EnumerateArray()
            .Select(entry => (Text(node, "id"), When(entry, "updatedAt"))))];
    }

    private sealed record WorkParts(List<MapIssue> Issues, List<MapRelation> Relations, Dictionary<string, DetailsForIssue> Details)
    {
        public WorkParts() : this([], [], []) { }
    }

    private async Task<(HashSet<string> Archived, HashSet<string> Reviews)> ReadLinkedAsync(
        List<MapIssue> issues, List<MapRelation> relations, CancellationToken ct)
    {
        var known = issues.Select(issue => issue.Id).ToHashSet();
        var placedByLinks = issues.Where(issue => issue.ParentId is null && issue.Labels.Exists(label => label.Name == "Review"))
            .Select(issue => issue.Id).ToHashSet();
        var asked = relations.Where(relation => placedByLinks.Contains(relation.From)).Select(relation => relation.To)
            .Concat(relations.Where(relation => placedByLinks.Contains(relation.To)).Select(relation => relation.From))
            .Where(id => !known.Contains(id)).ToHashSet();
        var linked = await IssuesByIdAsync("LinkedIssues", 100, asked, "id labels(first: 1, filter: { name: { eq: \"Review\" } }) { nodes { name } }", ct);
        return (
            [.. asked.Except(linked.Select(node => Text(node, "id")))],
            [.. linked.Where(node => node.GetProperty("labels").GetProperty("nodes").GetArrayLength() > 0).Select(node => Text(node, "id"))]);
    }

    private async Task<List<MapRelation>> RelationsAsync(JsonElement issue, CancellationToken ct)
    {
        var id = Text(issue, "id");
        var outgoing = await CollectAsync(issue, "relations", "IssueOutgoingPage", RelationFields,
            item => new MapRelation(Text(item, "id"), Text(item, "type"), id, Text(item.GetProperty("relatedIssue"), "id")), ct);
        var incoming = await CollectAsync(issue, "inverseRelations", "IssueIncomingPage", InverseRelationFields,
            item => new MapRelation(Text(item, "id"), Text(item, "type"), Text(item.GetProperty("issue"), "id"), id), ct);
        return [.. outgoing.Concat(incoming).Where(relation => relation.Type is "blocks" or "related")];
    }

    private static IEnumerable<string> Ancestors(JsonElement issue)
    {
        for (var parent = Optional(issue, "parent"); parent is { } above; parent = Optional(above, "parent"))
            yield return Text(above, "id");
    }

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
