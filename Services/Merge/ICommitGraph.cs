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

    /// <summary>The text of the file at this path from the root in the commit; null when it holds no such file.</summary>
    string? File(string commit, string path);

    /// <summary>Every path the commit holds a file, a link or a submodule at.</summary>
    IReadOnlyList<string> Files(string commit);

    /// <summary>The newest commits both hold: whatever else both hold is one of their ancestors.</summary>
    IReadOnlyList<string> MergeBases(string first, string second);

    /// <summary>Every path whose file differs between the two commits, a renamed file under both its names.</summary>
    IReadOnlyList<string> ChangedPaths(string from, string to);

    /// <summary>git's automatic merge of the two commits, in that parent order.</summary>
    AutomaticMerge Merge(string first, string second);

    /// <summary>What git's automatic merge of the two, which is clean, changes on the first, and the text of its file at this path, null when it holds none.</summary>
    (IReadOnlyList<FileChange> Changes, string? File) Merged(string first, string second, string path);

    /// <summary>Every commit the tips reach, each before its parents.</summary>
    IReadOnlyList<LoggedCommit> History(params string[] tips);

    /// <summary>The files each commit the tips reach changed, merges aside, a rename as one deleted and one added.</summary>
    IReadOnlyDictionary<string, IReadOnlyList<FileChange>> Changes(params string[] tips);

    /// <summary>The tree each of <paramref name="on"/> would have after a <c>git revert</c> of the commit, against its first parent; null where that conflicts.</summary>
    IReadOnlyList<string?> Undone(LoggedCommit commit, IReadOnlyList<string> on);
}
