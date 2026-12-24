namespace DynaDocs.Services.Map;

/// <summary>One read of a Project for the survey board: its open tickets and completed Reviews.</summary>
internal sealed record LinearBoardRead(LinearBoardRead.ProjectOnBoard Project, LinearWork Work)
{
    /// <param name="StatusType">Linear's Project status type; <c>completed</c> once it has landed.</param>
    /// <param name="Specs">The Project's documents titled <c>Spec: …</c>.</param>
    internal sealed record ProjectOnBoard(string Name, string StatusType, IReadOnlyList<Document> Specs);

    internal sealed record Document(string Title, string Url);
}
