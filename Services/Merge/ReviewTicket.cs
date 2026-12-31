namespace DynaDocs.Services.Merge;

internal sealed record ReviewTicket(string Key, string State, bool Done, bool IsReview, bool Deleted, IReadOnlyList<ReviewComment> Comments);
