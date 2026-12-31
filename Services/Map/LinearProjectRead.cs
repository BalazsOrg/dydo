namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

internal sealed record LinearProjectRead(
    string Project,
    IReadOnlyList<MapIssue> Open,
    IReadOnlyList<MapIssue> Outside,
    ILookup<string, MapIssue> Blockers,
    IReadOnlyDictionary<string, double> Priorities,
    IReadOnlyDictionary<string, LinearProjectRead.Parent> Parents)
{
    internal sealed record Parent(bool InProject, bool IsReview);
}
