namespace DynaDocs.Services.Map.Contract;

/// <summary>
/// One Project's work graph: its issues, the far ends outside it, none of them archived, and the relations
/// between them, deduplicated by id.
/// </summary>
internal sealed record MapGraph(
    MapGraphProject Project,
    List<MapIssue> Issues,
    List<MapIssue> External,
    List<MapRelation> Relations);
