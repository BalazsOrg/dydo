namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;

internal sealed partial class LinearReader
{
    // What blocks an issue. The blocker's Project says whether it is one of the surveyed Project's own.
    private const string BlockerFields = "id type issue { id project { id } }";
    private const string BlockersOfIssue =
        $$"""inverseRelations(first: 50) { nodes { {{BlockerFields}} } pageInfo { hasNextPage endCursor } }""";

    private const string ProjectIssuesQuery = $$"""
        query ProjectIssues($projectId: String!, $after: String) {
          project(id: $projectId) {
            id name
            issues(first: 55, after: $after, filter: {{OpenTickets}}) {
              pageInfo { hasNextPage endCursor }
              nodes { ...IssueFields {{BlockersOfIssue}} }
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
            nodes { id project { id } {{BlockersOfIssue}} }
          }
        }
        """;

    /// <summary>
    /// What <c>dydo survey</c> reads: a Project's open tickets, the free tickets outside it that its tickets block,
    /// and what blocks each. Linear filters both, and a closed blocker is looked up by its id, so the Project's
    /// closed tickets are never paged.
    /// </summary>
    public async Task<LinearProjectRead> ReadProjectAsync(string projectId, CancellationToken ct)
    {
        JsonElement project = default;
        var nodes = new List<JsonElement>();
        await PageAsync(ProjectIssuesQuery, new() { ["projectId"] = projectId },
            data =>
            {
                project = Found(data, "project", $"Linear has no project {projectId}.");
                return project.GetProperty("issues");
            },
            nodes.Add, ct);
        nodes.RemoveAll(IsArchived);
        var open = nodes.Select(ToIssue).ToList();

        var blocks = new List<Block>();
        foreach (var node in nodes)
            blocks.AddRange(await BlockersAsync(node, ct));

        var surveyed = Text(project, "id");
        var free = new List<JsonElement>();
        await PageAsync(FreeLinkedIssuesQuery, [], data => data.GetProperty("issues"), free.Add, ct);
        var fromProject = new List<Block>();
        foreach (var node in free.Where(node => ProjectOf(node) != surveyed))
            fromProject.AddRange((await BlockersAsync(node, ct)).Where(block => block.BlockerProject == surveyed));
        var outside = fromProject.Select(block => block.Blocked).ToHashSet();
        blocks.AddRange(fromProject);

        var issues = open.ToDictionary(issue => issue.Id);
        var asked = blocks.Select(block => block.Blocker).Concat(outside).Where(id => !issues.ContainsKey(id)).ToHashSet();
        foreach (var node in await IssuesByIdAsync("SurveyLinkedIssues", 100, asked, "...IssueFields", ct))
            issues[Text(node, "id")] = ToIssue(node);

        return new LinearProjectRead(
            Text(project, "name"), open,
            [.. outside.Where(issues.ContainsKey).Select(id => issues[id])],
            // Linear leaves an archived ticket out of the answer, and its link goes with it.
            blocks.Where(block => issues.ContainsKey(block.Blocker)).ToLookup(block => block.Blocked, block => issues[block.Blocker]),
            nodes.ToDictionary(node => Text(node, "id"), Priority));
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
