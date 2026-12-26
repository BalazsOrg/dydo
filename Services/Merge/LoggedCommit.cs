namespace DynaDocs.Services.Merge;

/// <summary>One commit as git logs it: its parents in order, its tree, and its whole message with <c>\n</c> line ends.</summary>
internal sealed record LoggedCommit(string Sha, IReadOnlyList<string> Parents, string Tree, string Message)
{
    public string Subject => Message.Split('\n', 2)[0];
}
