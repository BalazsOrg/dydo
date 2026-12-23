namespace DynaDocs.Services.Merge;

/// <summary>A Linear ticket a PASS names as its Review.</summary>
/// <param name="State">The status as the board shows it, such as <c>In Progress</c>.</param>
/// <param name="Done">Whether that status is of Linear's <c>completed</c> type; Canceled and Duplicate are not.</param>
/// <param name="IsReview">Whether it carries the label <c>Review</c> of the <c>Type</c> group.</param>
internal sealed record ReviewTicket(string Key, string State, bool Done, bool IsReview, bool Deleted, IReadOnlyList<ReviewComment> Comments);
