namespace DynaDocs.Services.Merge;

/// <summary>
/// One reviewer verdict line from a PR body: PASS or FAIL, its rubric, and the candidate and base SHAs
/// it names (lower-case, possibly abbreviated; null when the line names none). <see cref="Reviews"/> are
/// the keys of the Review tickets it names, each once: one in a PR, and none or its own on the Review itself.
/// </summary>
internal sealed record ReviewVerdict(bool Pass, string Rubric, string? Candidate, string? Base, IReadOnlyList<string> Reviews);
