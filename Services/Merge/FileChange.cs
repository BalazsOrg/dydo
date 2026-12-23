namespace DynaDocs.Services.Merge;

/// <summary>One file a commit changed, with git's one-letter status, such as <c>A</c> or <c>D</c>.</summary>
internal readonly record struct FileChange(string Status, string Path);
