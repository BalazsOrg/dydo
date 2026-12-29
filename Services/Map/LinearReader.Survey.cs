namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;

internal sealed partial class LinearReader
{
    // What blocks an issue. The blocker's Project says whether it is one of the surveyed Project's own. Linear counts
    // about 3.5 points for each relation asked for (2026-12-24), so a page holds many issues or many relations.
    private const string BlockerFields = "id type issue { id project { id } }";
    private const string BlockersPage = $$"""{ nodes { {{BlockerFields}} } pageInfo { hasNextPage endCursor } }""";

    private const string ProjectIssuesQuery = $$"""
        query ProjectIssues($projectId: String!, $after: String) {
          project(id: $projectId) {
            id name
            issues(first: 80, after: $after, filter: {{OpenTickets}}) {
              pageInfo { hasNextPage endCursor }
              nodes {
                ...IssueFields
                parent { project { id } labels(first: 10) { nodes { name color } } }
                inverseRelations(first: 25) {{BlockersPage}}
              }
            }
          }
        }
        """ + IssueFields;

    // A ticket outside the Project that only its closed tickets block is found from its own side, because asking those
    // would page every closed ticket. Once either end of a `blocks` link is closed, Linear counts the link under
    // hasRelatedRelations; hasBlockedByRelations sees open blockers only.
    private const string FreeLinkedIssuesQuery = $$"""
        query FreeLinkedIssues($after: String) {
          issues(first: 250, after: $after, filter: { and: [{{OpenTickets}}, { assignee: { null: true } }, { hasRelatedRelations: { eq: true } }] }) {
            pageInfo { hasNextPage endCursor }
            nodes { id project { id } inverseRelations(first: 10) {{BlockersPage}} }
          }
        }
        """;

    /// <summary>
    /// What <c>dydo survey</c> reads: a Project's open tickets, the free tickets outside it that its tickets block,
    /// and what blocks each. Linear filters both, and a closed blocker is looked up by its id, so the Project's
    /// closed tickets are never paged.
    /// </summary>
    public Task<LinearProjectRead> ReadProjectAsync(string projectId, CancellationToken ct) =>
        ReadConsistentlyAsync(() => ReadProjectOnceAsync(projectId, ct));

    private async Task<LinearProjectRead> ReadProjectOnceAsync(string projectId, CancellationToken ct)
    {
        JsonElement project = default;
        var nodes = new List<JsonElement>();
        await PageAsync(ProjectIssuesQuery, new() { ["projectId"] = projectId },
            data =>
            {
                project = Found(data, "project", $"Linear has no project {projectId}.");
                return project.GetProperty("issues");
            },
            UniqueTickets(nodes.Add), ct);
        nodes.RemoveAll(IsArchived);
        var open = nodes.Select(ToIssue).ToList();

        var blocks = new List<Block>();
        foreach (var node in nodes)
            blocks.AddRange(await BlockersAsync(node, ct));

        var intoOthers = await BlocksIntoOthersAsync(Text(project, "id"), ct);
        var outside = intoOthers.Select(block => block.Blocked).ToHashSet();
        blocks.AddRange(intoOthers);

        var issues = open.ToDictionary(issue => issue.Id);
        var asked = blocks.Select(block => block.Blocker).Concat(outside).Where(id => !issues.ContainsKey(id)).ToHashSet();
        foreach (var node in await IssuesByIdAsync("SurveyLinkedIssues", 100, asked, "...IssueFields", ct))
            issues[Text(node, "id")] = ToIssue(node);

        return new LinearProjectRead(
            Text(project, "name"), open,
            [.. outside.Where(issues.ContainsKey).Select(id => issues[id])],
            // Linear leaves an archived ticket out of the answer, and its link goes with it.
            blocks.Where(block => issues.ContainsKey(block.Blocker)).ToLookup(block => block.Blocked, block => issues[block.Blocker]),
            nodes.ToDictionary(node => Text(node, "id"), Priority),
            nodes.Select(node => Optional(node, "parent")).OfType<JsonElement>()
                .DistinctBy(parent => Text(parent, "id")).ToDictionary(parent => Text(parent, "id"),
                    parent => new LinearProjectRead.Parent(ProjectOf(parent) == Text(project, "id"), Labels(parent).Any(IssueRules.IsReviewLabel))));
    }

    // The Project's tickets that block a free ticket outside it. Few tickets have more than ten links into them; those
    // are read again by id, many to a request.
    private async Task<List<Block>> BlocksIntoOthersAsync(string projectId, CancellationToken ct)
    {
        var free = new List<JsonElement>();
        await PageAsync(FreeLinkedIssuesQuery, [], data => data.GetProperty("issues"),
            UniqueTickets(node =>
            {
                if (ProjectOf(node) != projectId)
                    free.Add(node);
            }), ct);
        var byLength = free.ToLookup(node => PageState(node.GetProperty("inverseRelations")).More);
        var longer = await IssuesByIdAsync("LongLinkedIssues", 25, [.. byLength[true].Select(node => Text(node, "id"))],
            $"id inverseRelations(first: 100) {BlockersPage}", ct);

        var blocks = new List<Block>();
        foreach (var node in byLength[false].Concat(longer))
            blocks.AddRange((await BlockersAsync(node, ct)).Where(block => block.BlockerProject == projectId));
        return blocks;
    }

    private async Task<List<Block>> BlockersAsync(JsonElement issue, CancellationToken ct)
    {
        var id = Text(issue, "id");
        var incoming = await CollectAsync(issue, "inverseRelations", "IssueIncomingPage", BlockerFields,
            item => (Type: Text(item, "type"), Blocker: item.GetProperty("issue")), ct);
        return [.. incoming.Where(relation => relation.Type == "blocks")
            .Select(relation => new Block(Text(relation.Blocker, "id"), ProjectOf(relation.Blocker), id))];
    }

    private static string? ProjectOf(JsonElement issue) =>
        Optional(issue, "project") is { } project ? Text(project, "id") : null;

    private readonly record struct Block(string Blocker, string? BlockerProject, string Blocked);
}
