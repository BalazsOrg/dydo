namespace DynaDocs.Services.Map;

internal sealed record LinearBoardRead(
    LinearBoardRead.ProjectOnBoard Project,
    LinearWork Work,
    IReadOnlyDictionary<string, string> ClosedInside,
    IReadOnlyList<Contract.MapIssue> OutsideChildren,
    ILookup<string, string> OpenBlockers)
{
    internal sealed record ProjectOnBoard(string Name, string StatusType, IReadOnlyList<Document> Specs);

    internal sealed record Document(string Title, string Url);
}
