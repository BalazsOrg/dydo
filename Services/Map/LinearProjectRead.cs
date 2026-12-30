namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

/// <summary>One Project read for <c>dydo survey</c>.</summary>
/// <param name="Open">The Project's open tickets.</param>
/// <param name="Outside">Open, unassigned tickets outside the Project that a ticket of the Project blocks.</param>
/// <param name="Blockers">By ticket id, what blocks it, open or closed; for one outside, only the Project's tickets.</param>
/// <param name="Priorities">Each open ticket's Linear priority by its id; 0 is no priority.</param>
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
