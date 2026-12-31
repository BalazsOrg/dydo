namespace DynaDocs.Services.Merge;

internal sealed record ReviewVerdict(bool Pass, string Rubric, string? Candidate, string? Base, IReadOnlyList<string>? Reviews);
