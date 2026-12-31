namespace DynaDocs.Services;

using System.Text;

internal static class RequiredText
{
    internal const int MaxCheckedLength = 16_384;

    internal static bool MayMatch(string command, string[][] required) =>
        command.Length > MaxCheckedLength
        || !Ascii.IsValid(command)
        || required.All(texts => texts.Any(text => command.Contains(text, StringComparison.OrdinalIgnoreCase)));
}
