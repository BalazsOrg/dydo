namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

internal static class IssueRules
{
    public static bool IsOpen(this MapIssue issue) => issue.State.Type is not ("completed" or "canceled" or "duplicate");

    public static bool HasLabel(this MapIssue issue, string name) =>
        issue.Labels.Exists(label => label.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsReviewLabel(MapLabel label) => label.Name.Equals("Review", StringComparison.OrdinalIgnoreCase);
}
