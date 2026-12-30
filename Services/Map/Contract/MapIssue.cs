namespace DynaDocs.Services.Map.Contract;

/// <summary>
/// One issue as the viewer sees it; <see cref="Assignee"/> is a display name. <see cref="Labels"/> is
/// always present and empty when the issue has none. <see cref="ClosedAt"/> is when it was completed or
/// canceled, null while it is open; both times are Linear's ISO timestamps. <see cref="DueDate"/> is a day, such as
/// <c>2027-01-02</c>. <see cref="Now"/> names the started sub-tickets and Reviews, as <c>dydo survey board</c> prints them after
/// <c>now:</c>; it is null without one, and for an issue outside the Project. <see cref="ClosedInside"/> counts the closed sub-tickets, at any
/// depth, that the map leaves out; each counts at the nearest ticket above it on the map. <see cref="ClosedBlockers"/> names
/// the closed tickets that blocked it and that the map leaves out, null without one.
/// </summary>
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
