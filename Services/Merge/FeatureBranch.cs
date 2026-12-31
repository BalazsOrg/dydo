namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

internal static partial class FeatureBranch
{
    private static readonly Dictionary<string, string> NoEnvironment = [];

    public static bool IsValid(string name, string root) =>
        PatternRegex().IsMatch(name)
        && GitRunner.RunIsolated(root, NoEnvironment, "check-ref-format", "--branch", name).Ok;

    [GeneratedRegex(@"\Afeature/[A-Za-z0-9][A-Za-z0-9._-]*(/[A-Za-z0-9][A-Za-z0-9._-]*)*\z")]
    private static partial Regex PatternRegex();
}
