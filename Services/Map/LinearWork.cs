namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

/// <summary>
/// The tickets of one read with everything the board and the map compute from. A relation's other end is an id alone,
/// and need not be among the issues. Every issue has its details.
/// </summary>
/// <param name="OtherReviews">The ids of Reviews outside the issues that a Review without a parent is linked to.</param>
internal sealed record LinearWork(
    IReadOnlyList<MapIssue> Issues,
    IReadOnlyList<MapRelation> Relations,
    IReadOnlyDictionary<string, LinearWork.DetailsForIssue> Details,
    IReadOnlySet<string> OtherReviews)
{
    /// <param name="Ancestors">The ids of its parent, that one's parent and so on, closed ones included, five deep.</param>
    internal sealed record DetailsForIssue(
        DateTimeOffset Created,
        DateTimeOffset Updated,
        IReadOnlyList<Attachment> Attachments,
        IReadOnlyList<Comment> Comments,
        ParentOfIssue? Parent,
        IReadOnlyList<string> Ancestors)
    {
        public int AgeInDays(DateTimeOffset now) => Math.Max(0, (now - Created).Days);

        /// <summary>The last sign of life Linear records: its last update, or the newest comment when that is later.</summary>
        public DateTimeOffset LastSign => Comments.Select(comment => comment.Created).Append(Updated).Max();
    }

    internal sealed record ParentOfIssue(string StateType, IReadOnlyList<MapLabel> Labels);

    internal sealed record Attachment(DateTimeOffset Created, string Title, string Url);

    internal sealed record Comment(DateTimeOffset Created, string Body, bool IsReply);
}
