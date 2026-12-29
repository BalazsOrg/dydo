namespace DynaDocs.Services.Map;

/// <summary>One read of a Project for the survey board: its open tickets and completed Reviews.</summary>
/// <param name="ClosedInside">How many closed tickets sit under an open one, each counted at the nearest open ticket above it.</param>
/// <param name="OpenBlockers">The keys of the open tickets that block an open one, by the blocked one's id.</param>
internal sealed record LinearBoardRead(
    LinearBoardRead.ProjectOnBoard Project,
    LinearWork Work,
    IReadOnlyDictionary<string, int> ClosedInside,
    ILookup<string, string> OpenBlockers)
{
    /// <param name="StatusType">Linear's Project status type; <c>completed</c> once it has landed.</param>
    /// <param name="Specs">The Project's documents titled <c>Spec: …</c>.</param>
    internal sealed record ProjectOnBoard(string Name, string StatusType, IReadOnlyList<Document> Specs);

    internal sealed record Document(string Title, string Url);
}
