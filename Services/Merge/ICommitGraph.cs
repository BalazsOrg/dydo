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
    /// The commit through which <paramref name="head"/> came into <paramref name="tip"/>: the oldest on the first-parent line that holds it.
    /// Null when the head is on that line itself, so nothing brought it in.
    /// </summary>
    LoggedCommit? EntryOf(string tip, string head);

    /// <summary>The commit's tree and its parents, in order.</summary>
    (string Tree, IReadOnlyList<string> Parents) Read(string commit);

    /// <summary>git's automatic merge of the two commits, in that parent order.</summary>
    AutomaticMerge Merge(string first, string second);

    /// <summary>
    /// The merges on <paramref name="tip"/>'s first-parent line that brought in the commits <paramref name="head"/> builds on,
    /// and the last merge of <paramref name="branch"/> there when the head holds it.
    /// </summary>
    IReadOnlyList<string> Landings(string tip, string branch, string head);

    /// <summary>The commits, merges aside, that the merge brought into its first parent; newest first.</summary>
    IReadOnlyList<LoggedCommit> Brought(string merge);

    /// <summary>The commits of <paramref name="tips"/>, merges aside, that descend from <paramref name="commit"/>; newest first.</summary>
    IReadOnlyList<LoggedCommit> Since(string commit, params string[] tips);

    /// <summary>Those of <paramref name="later"/> that change exactly what a clean <c>git revert</c> of <paramref name="commit"/> would.</summary>
    IReadOnlyList<LoggedCommit> Undoing(string commit, IReadOnlyList<LoggedCommit> later);
}
