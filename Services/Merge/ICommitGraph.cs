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

    /// <summary>The merges on <paramref name="tip"/>'s first-parent line whose subject names <paramref name="branch"/> as the PR's branch, newest first.</summary>
    IReadOnlyList<string> LandedFrom(string tip, string branch);

    /// <summary>
    /// The files whose change by an earlier merge neither <paramref name="tip"/> nor its automatic merge with
    /// <paramref name="head"/> holds; none when the two conflict.
    /// </summary>
    IReadOnlyList<string> LeftOut((string Parent, string Merge) landing, string tip, string head);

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
