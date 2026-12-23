namespace DynaDocs.Services.Merge;

/// <summary>What the caller typed: the PR, the two pins as given, unchecked, and whether to merge at all.</summary>
/// <param name="Head">The PR head the reviewer passed.</param>
/// <param name="Target">The target branch tip the caller pinned; a target at any other tip is refused.</param>
internal sealed record MergeRequest(int Number, string? Head, string? Target, bool DryRun);
