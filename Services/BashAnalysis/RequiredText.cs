namespace DynaDocs.Services;

using System.Text;

/// <summary>
/// Text a command must hold before a pattern can match it, so a pattern that cannot match is never
/// built: a NonBacktracking pattern is built at run time, in every guard process (DYD-2091). Each
/// inner list is one requirement, met by any of its texts; every match must meet all of them. No
/// requirement means the pattern always runs. RequiredTextTests proves each against its pattern.
/// </summary>
internal static class RequiredText
{
    // A longer command runs every pattern, so its time limits decide as they would without this check.
    internal const int MaxCheckedLength = 16_384;

    /// <summary>
    /// False only when no match is possible. IgnoreCase also pairs letters outside ASCII with ASCII
    /// ones, such as the Kelvin sign with k, so a command that is not all ASCII runs every pattern.
    /// </summary>
    internal static bool MayMatch(string command, string[][] required) =>
        command.Length > MaxCheckedLength
        || !Ascii.IsValid(command)
        || required.All(texts => texts.Any(text => command.Contains(text, StringComparison.OrdinalIgnoreCase)));
}
