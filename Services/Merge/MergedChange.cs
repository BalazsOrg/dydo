namespace DynaDocs.Services.Merge;

/// <summary>What git's automatic merge of a head changes on the target.</summary>
/// <param name="Files">Every changed file; a moved one as a <c>D</c> under its old name and an <c>A</c> under its new one.</param>
/// <param name="Moves">The moves git recognises: at least half of the file is the same.</param>
/// <param name="Profile">The text of the merged tree's <c>dytest.profile.json</c>; null when it holds none.</param>
internal sealed record MergedChange(IReadOnlyList<FileChange> Files, IReadOnlyList<(string From, string To)> Moves, string? Profile);
