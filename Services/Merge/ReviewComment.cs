namespace DynaDocs.Services.Merge;

/// <summary>One comment on a Review ticket, where its reviewer writes the verdict.</summary>
internal sealed record ReviewComment(string Url, string Body);
