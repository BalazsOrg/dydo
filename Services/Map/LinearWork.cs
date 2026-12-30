namespace DynaDocs.Services.Map;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map.Contract;

internal sealed partial record LinearWork(
    IReadOnlyList<MapIssue> Issues,
    IReadOnlyList<MapRelation> Relations,
    IReadOnlyDictionary<string, LinearWork.DetailsForIssue> Details,
    IReadOnlySet<string> OtherReviews)
{
    internal sealed record DetailsForIssue(
        DateTimeOffset Created,
        DateTimeOffset Changed,
        IReadOnlyList<Attachment> Attachments,
        IReadOnlyList<Comment> Comments,
        ParentOfIssue? Parent,
        IReadOnlyList<string> Ancestors)
    {
        public int AgeInDays(DateTimeOffset now) => Math.Max(0, (now - Created).Days);

        public DateTimeOffset LastSign => Comments.Where(comment => comment.IsLiveness).Select(comment => comment.Created).Append(Changed).Max();
    }

    internal sealed record ParentOfIssue(string StateType, IReadOnlyList<MapLabel> Labels);

    internal sealed record Attachment(DateTimeOffset Created, string Title, string Url);

    internal sealed record Comment(DateTimeOffset Created, string Body, bool IsReply)
    {
        public bool IsLiveness => !IsReply && Liveness().IsMatch(Body);
    }

    [GeneratedRegex(@"^[*_`\s]*liveness\s+(?:\d{4}-\d{2}-\d{2}[T ])?\d{1,2}:\d{2}(?::\d{2}(?:\.\d+)?)?\s*(?:Z|UTC|\+00:00)?[*_`]*:[*_`]*\s+\S", RegexOptions.IgnoreCase)]
    private static partial Regex Liveness();
}
