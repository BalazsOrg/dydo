namespace DynaDocs.Services.Map.Contract;

internal sealed record MapGraph(
    MapGraphProject Project,
    List<MapIssue> Issues,
    List<MapIssue> External,
    List<MapRelation> Relations);
