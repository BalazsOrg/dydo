namespace DynaDocs.Services.Map.Contract;

internal sealed record MapIssue(
    string Id,
    string Identifier,
    string Title,
    string Url,
    MapIssueState State,
    string? Assignee,
    string? ParentId,
    MapIssueTeam Team,
    MapIssueProject? Project,
    List<MapLabel> Labels,
    string CreatedAt,
    string? ClosedAt,
    string? DueDate,
    List<MapPart>? Now = null,
    int ClosedInside = 0,
    List<MapPart>? ClosedBlockers = null);
