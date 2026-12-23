namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

/// <summary>One read of a Project's open work and completed Reviews. Every graph issue of the Project has its details.</summary>
internal sealed record LinearBoardRead(MapGraph Graph, IReadOnlyDictionary<string, LinearBoardRead.DetailsForIssue> Details)
{
    internal sealed record DetailsForIssue(
        DateTimeOffset Created,
        IReadOnlyList<Attachment> Attachments,
        IReadOnlyList<Comment> Comments,
        IReadOnlyList<MapLabel> ParentLabels)
    {
        public int AgeInDays(DateTimeOffset now) => Math.Max(0, (now - Created).Days);
    }

    internal sealed record Attachment(DateTimeOffset Created, string Title, string Url);

    internal sealed record Comment(DateTimeOffset Created, string Body, bool IsReply);
}
