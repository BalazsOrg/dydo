namespace DynaDocs.Services.Merge;

/// <summary>
/// What git knows of the commits a merge joins. Every commit is a full SHA; a question git cannot answer
/// ends the run (<see cref="MergeStop"/>), so an answer is always one git gave.
/// </summary>
internal interface ICommitGraph
{
    /// <summary>Makes the commits and their history readable, fetching from origin those the checkout lacks.</summary>
    void Require(params string[] commits);

    /// <summary>Whether <paramref name="commit"/> is <paramref name="tip"/> or one of its ancestors.</summary>
    bool Contains(string tip, string commit);

    /// <summary>
    /// The commits <paramref name="tip"/> holds and <paramref name="head"/> does not whose message says
    /// <c>This reverts commit</c>, newest first, each with the commit it reverted; one that names a commit
    /// <paramref name="tip"/> does not hold reverted nothing here and is left out.
    /// </summary>
    IReadOnlyList<(string Revert, string Reverted)> RevertsSince(string head, string tip);

    /// <summary>
    /// The commit on <paramref name="tip"/>'s first-parent line that landed the PR: the newest whose subject names it, as GitHub and
    /// <c>dydo merge</c> write it, whatever its parents are, or else the merge that has <paramref name="head"/> as another parent; null when neither is there.
    /// </summary>
    string? LandingOf(string tip, int pullRequest, string head);

    /// <summary>The commit's whole message, with <c>\n</c> line ends.</summary>
    string Message(string commit);

    /// <summary>The commit's tree and its parents, in order.</summary>
    (string Tree, IReadOnlyList<string> Parents) Read(string commit);

    /// <summary>git's automatic merge of the two commits, in that parent order.</summary>
    AutomaticMerge Merge(string first, string second);
}
