namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

/// <summary>
/// One read of a Project's open tickets and completed Reviews. A relation's other end is an id alone, and need not
/// be among the issues. Every issue has its details.
/// </summary>
/// <param name="OtherReviews">The ids of Reviews outside the issues that a Review without a parent is linked to.</param>
internal sealed record LinearBoardRead(
    LinearBoardRead.ProjectOnBoard Project,
    IReadOnlyList<MapIssue> Issues,
    IReadOnlyList<MapRelation> Relations,
    IReadOnlyDictionary<string, LinearBoardRead.DetailsForIssue> Details,
    IReadOnlySet<string> OtherReviews)
{
    /// <param name="StatusType">Linear's Project status type; <c>completed</c> once it has landed.</param>
    /// <param name="Specs">The Project's documents titled <c>Spec: …</c>.</param>
    internal sealed record ProjectOnBoard(string Name, string StatusType, IReadOnlyList<Document> Specs);

    internal sealed record Document(string Title, string Url);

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
