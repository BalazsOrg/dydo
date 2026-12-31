namespace DynaDocs.Services.Merge;

internal sealed record MergeRequest(int Number, string? Head, string? Target, bool DryRun);
