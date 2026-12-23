namespace DynaDocs.Services.Merge;

/// <summary>One commit on a branch's first-parent line: its parents in order, and its whole message with <c>\n</c> line ends.</summary>
internal sealed record TargetCommit(string Sha, IReadOnlyList<string> Parents, string Message)
{
    public string Subject => Message.Split('\n')[0];
}
