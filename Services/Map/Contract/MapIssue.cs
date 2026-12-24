namespace DynaDocs.Services.Map.Contract;

/// <summary>
/// One issue as the viewer sees it; <see cref="Assignee"/> is a display name. <see cref="Labels"/> is
/// always present and empty when the issue has none. <see cref="ClosedAt"/> is when it was completed or
/// canceled, null while it is open; both times are Linear's ISO timestamps. <see cref="Work"/> is null when there
/// is none to show, and for an issue outside the Project.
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
    MapWork? Work = null);
