namespace DynaDocs.Services.Merge;

/// <summary>
/// What git knows of the commits a merge joins. Every commit is a full SHA; a question git cannot answer
/// ends the run (<see cref="MergeStop"/>), so an answer is always one git gave.
/// </summary>
internal interface ICommitGraph
{
    /// <summary>Makes the commits and their history readable, fetching from origin those the checkout lacks.</summary>
    void Require(params string[] commits);

    /// <summary>The commits on <paramref name="tip"/>'s first-parent line that <paramref name="head"/> does not hold, newest first.</summary>
    IReadOnlyList<TargetCommit> LineSince(string tip, string head);

    /// <summary>The commit's tree and its parents, in order.</summary>
    (string Tree, IReadOnlyList<string> Parents) Read(string commit);

    /// <summary>git's automatic merge of the two commits, in that parent order.</summary>
    AutomaticMerge Merge(string first, string second);
}
