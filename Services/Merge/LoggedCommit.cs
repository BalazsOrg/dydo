namespace DynaDocs.Services.Merge;

internal sealed record LoggedCommit(string Sha, IReadOnlyList<string> Parents, string Tree, string Message)
{
    public string Subject => Message.Split('\n', 2)[0];
}
