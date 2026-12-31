namespace DynaDocs.Services;

internal sealed record MergeRoute(MergeRouteKind Kind, string Form, string? Destination = null, string? Directory = null)
{
    public const string CurrentBranch = "HEAD";

    public const string Upstream = "@{upstream}";
}
