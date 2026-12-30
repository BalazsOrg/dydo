namespace DynaDocs.Services.Map;

using System.Text.Json;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// Reads teams, a team's projects, and one Project's work from Linear, fresh on every call. The map, the board and
/// the survey each have their own read. Linear filters the issues of all three, a relation names its far end by id,
/// every connection passes `first` so one page stays under Linear's 10k complexity cap, and a nested list that
/// overflows its first page is followed.
/// </summary>
internal sealed partial class LinearReader(LinearGraphQL linear)
{
    private const string IssueFields = """
        fragment IssueFields on Issue {
          id identifier title url archivedAt priority createdAt completedAt canceledAt dueDate
          state { name type color }
          assignee { name }
          parent { id identifier }
          team { id key }
          project { id name }
          labels(first: 10) { nodes { name color } }
        }
        """;

    private const string TeamsQuery = """
        query Teams($after: String) {
          teams(first: 100, after: $after) {
            nodes { id key name }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    private const string TeamProjectsQuery = """
        query TeamProjects($teamId: String!, $after: String) {
          team(id: $teamId) {
            projects(first: 100, after: $after) {
              nodes { id name url status { name type } targetDate completedAt canceledAt }
              pageInfo { hasNextPage endCursor }
            }
          }
        }
        """;

    public async Task<List<MapTeam>> GetTeamsAsync(CancellationToken ct)
    {
        var teams = new List<MapTeam>();
        await PageAsync(TeamsQuery, new(), data => data.GetProperty("teams"),
            node => teams.Add(new MapTeam(Text(node, "id"), Text(node, "key"), Text(node, "name"))), ct);
        return [.. teams.OrderBy(team => team.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public async Task<List<MapProject>> GetProjectsAsync(string teamId, CancellationToken ct)
    {
        var projects = new List<MapProject>();
        await PageAsync(TeamProjectsQuery, new() { ["teamId"] = teamId },
            data => Found(data, "team", $"Linear has no team {teamId}.").GetProperty("projects"),
            node => projects.Add(ToProject(node)), ct);
        return [.. projects.OrderBy(project => project.Name, StringComparer.OrdinalIgnoreCase)];
    }

    // QUIRK(Linear): a ticket repeated while paging may have displaced another, so the whole read starts over.
    private static async Task<T> ReadConsistentlyAsync<T>(Func<Task<T>> read)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return await read(); }
            catch (IncompleteReadException ex)
            {
                if (attempt == 2)
                    throw MapApiException.LinearError($"Incomplete Linear read after one retry: {ex.Message} Please retry.");
            }
        }
    }

    private sealed class IncompleteReadException(string message) : Exception(message);

    // IDs must be unique within one issue connection, not across independent queries.
    private static Action<JsonElement> UniqueTickets(Action<JsonElement> accept)
    {
        var seen = new HashSet<string>();
        return node =>
        {
            if (!seen.Add(Text(node, "id")))
                throw new IncompleteReadException("Linear repeated a ticket while paging.");
            accept(node);
        };
    }

    private async Task PageAsync(
        string query,
        Dictionary<string, string?> variables,
        Func<JsonElement, JsonElement> connectionOf,
        Action<JsonElement> onNode,
        CancellationToken ct)
    {
        var more = true;
        while (more)
        {
            var connection = connectionOf(await linear.QueryAsync(query, variables, ct));
            foreach (var node in connection.GetProperty("nodes").EnumerateArray())
                onNode(node);
            (more, variables["after"]) = PageState(connection);
        }
    }

    private static (bool More, string? Cursor) PageState(JsonElement connection)
    {
        var pageInfo = connection.GetProperty("pageInfo");
        return (pageInfo.GetProperty("hasNextPage").GetBoolean(), OptionalText(pageInfo, "endCursor"));
    }

    private static JsonElement Found(JsonElement data, string field, string notFound) =>
        Optional(data, field) ?? throw MapApiException.NotFound(notFound);

    private static MapProject ToProject(JsonElement node)
    {
        var status = node.GetProperty("status");
        return new MapProject(Text(node, "id"), Text(node, "name"), Text(node, "url"),
            new MapProjectStatus(Text(status, "name"), Text(status, "type")),
            OptionalText(node, "targetDate"), OptionalText(node, "completedAt"), OptionalText(node, "canceledAt"));
    }

    private static MapIssue ToIssue(JsonElement node)
    {
        var state = node.GetProperty("state");
        var team = node.GetProperty("team");
        var closed = Text(state, "type") switch
        {
            "completed" => "completedAt",
            "canceled" or "duplicate" => "canceledAt",
            _ => null,
        };
        return new MapIssue(
            Text(node, "id"), Text(node, "identifier"), Text(node, "title"), Text(node, "url"),
            new MapIssueState(Text(state, "name"), Text(state, "type"), Text(state, "color")),
            Optional(node, "assignee") is { } assignee ? Text(assignee, "name") : null,
            Optional(node, "parent") is { } parent ? Text(parent, "id") : null,
            new MapIssueTeam(Text(team, "id"), Text(team, "key")),
            Optional(node, "project") is { } project ? new MapIssueProject(Text(project, "id"), Text(project, "name")) : null,
            Labels(node),
            Text(node, "createdAt"),
            closed is null ? null : OptionalText(node, closed),
            OptionalText(node, "dueDate"));
    }

    private static List<MapLabel> Labels(JsonElement node) =>
        Optional(node, "labels") is { } labels
            ? [.. labels.GetProperty("nodes").EnumerateArray().Select(label => new MapLabel(Text(label, "name"), Text(label, "color")))]
            : [];

    // Linear always sends priority; the viewer's end-to-end fake Linear does not, so absent reads as none.
    private static double Priority(JsonElement issue) => Optional(issue, "priority")?.GetDouble() ?? 0;

    private static bool IsArchived(JsonElement issue) => OptionalText(issue, "archivedAt") != null;

    private static JsonElement? Optional(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

    private static string? OptionalText(JsonElement element, string name) => Optional(element, name)?.GetString();

    private static string Text(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new InvalidOperationException($"Linear sent null {name}.");
}
