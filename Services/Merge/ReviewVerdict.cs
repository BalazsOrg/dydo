namespace DynaDocs.Services.Merge;

/// <summary>
/// One reviewer verdict line from a PR body: PASS or FAIL, its rubric, and the candidate and base SHAs
/// it names (lower-case, possibly abbreviated; null when the line names none). <see cref="Review"/> is the
/// key of the Review ticket it names, null when it names none or more than one.
/// </summary>
internal sealed record ReviewVerdict(bool Pass, string Rubric, string? Candidate, string? Base, string? Review);
