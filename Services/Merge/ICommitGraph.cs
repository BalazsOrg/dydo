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

    /// <summary>The merge commits <paramref name="head"/> holds and <paramref name="tip"/> does not, newest first.</summary>
    IReadOnlyList<string> MergesSince(string tip, string head);

    /// <summary>The commit on <paramref name="tip"/>'s first-parent line that brought <paramref name="commit"/> in; null when none did.</summary>
    string? LandingOf(string tip, string commit);

    /// <summary>The commit's whole message, with <c>\n</c> line ends.</summary>
    string Message(string commit);

    /// <summary>The commit's tree and its parents, in order.</summary>
    (string Tree, IReadOnlyList<string> Parents) Read(string commit);

    /// <summary>git's automatic merge of the two commits, in that parent order.</summary>
    AutomaticMerge Merge(string first, string second);
}
