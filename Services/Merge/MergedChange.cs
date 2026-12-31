namespace DynaDocs.Services.Merge;

internal sealed record MergedChange(IReadOnlyList<FileChange> Files, string? Profile);
