namespace DynaDocs.Services.Map;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map.Contract;

/// <summary>
/// The tickets of one read with everything the board and the map compute from. A relation's other end is an id alone,
/// and need not be among the issues. Every issue has its details.
/// </summary>
/// <param name="OtherReviews">The ids of Reviews outside the issues that a Review without a parent is linked to.</param>
internal sealed partial record LinearWork(
    IReadOnlyList<MapIssue> Issues,
    IReadOnlyList<MapRelation> Relations,
    IReadOnlyDictionary<string, LinearWork.DetailsForIssue> Details,
    IReadOnlySet<string> OtherReviews)
{
    /// <param name="Changed">When a started ticket last changed, comments aside; for any other, when it was opened.</param>
    /// <param name="Ancestors">The ids of its parent, that one's parent and so on, closed ones included, five deep.</param>
    internal sealed record DetailsForIssue(
        DateTimeOffset Created,
        DateTimeOffset Changed,
        IReadOnlyList<Attachment> Attachments,
        IReadOnlyList<Comment> Comments,
        ParentOfIssue? Parent,
        IReadOnlyList<string> Ancestors)
    {
        public int AgeInDays(DateTimeOffset now) => Math.Max(0, (now - Created).Days);

        /// <summary>When its quiet time starts: its last change, or its newest <c>liveness</c> comment when that is later (DR 070 §14).</summary>
        public DateTimeOffset LastSign => Comments.Where(comment => comment.IsLiveness).Select(comment => comment.Created).Append(Changed).Max();
    }

    internal sealed record ParentOfIssue(string StateType, IReadOnlyList<MapLabel> Labels);

    internal sealed record Attachment(DateTimeOffset Created, string Title, string Url);

    internal sealed record Comment(DateTimeOffset Created, string Body, bool IsReply)
    {
        /// <summary>It opens <c>liveness &lt;UTC time&gt;: &lt;outcome&gt;</c>, as the officer who checked a quiet ticket writes it.</summary>
        public bool IsLiveness => !IsReply && Liveness().IsMatch(Body);
    }

    // "liveness 2026-12-23T12:00:00Z: alive", "liveness 2026-12-17 07:10 UTC: record behind. …"
    [GeneratedRegex(@"^[*_`\s]*liveness\s+(?:\d{4}-\d{2}-\d{2}[T ])?\d{1,2}:\d{2}(?::\d{2}(?:\.\d+)?)?\s*(?:Z|UTC|\+00:00)?[*_`]*:[*_`]*\s+\S", RegexOptions.IgnoreCase)]
    private static partial Regex Liveness();
}
