namespace DynaDocs.Services.Merge;

/// <summary>
/// One reviewer verdict. A PASS holds its line's rubric, and the candidate and base SHAs
/// it names (lower-case, possibly abbreviated; null when the line names none). <see cref="Reviews"/> are
/// the keys its <c>review</c> fields name, each once: null without such a field, and none when a field names no ticket.
/// A FAIL holds only the candidate it rejects, since it refuses whatever else it says.
/// </summary>
internal sealed record ReviewVerdict(bool Pass, string Rubric, string? Candidate, string? Base, IReadOnlyList<string>? Reviews);
