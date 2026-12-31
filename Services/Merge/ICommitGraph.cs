namespace DynaDocs.Services.Merge;

internal interface ICommitGraph
{
    void Require(params string[] commits);

    bool Contains(string tip, string commit);

    LoggedCommit? EntryOf(string tip, string head);

    (string Tree, IReadOnlyList<string> Parents) Read(string commit);

    string? File(string commit, string path);

    IReadOnlyList<string> Files(string commit);

    IReadOnlyList<string> MergeBases(string first, string second);

    IReadOnlyList<string> ChangedPaths(string from, string to);

    AutomaticMerge Merge(string first, string second);

    MergedChange Merged(string target, string head);

    IReadOnlyList<LoggedCommit> History(params string[] tips);

    IReadOnlyDictionary<string, IReadOnlyList<FileChange>> Changes(params string[] tips);

    IReadOnlyList<string?> Undone(LoggedCommit commit, IReadOnlyList<string> on);
}
