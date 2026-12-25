namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>The wording of a refusal already decided: this picks the text and never whether a command runs.</summary>
public partial class BashCommandAnalyzer
{
    /// <summary>
    /// <paramref name="reason"/>, except that a plain <c>git worktree remove</c>, refused with the hint for deleted
    /// branches, gets the one the forced forms get (guard-system-bash.md §1).
    /// </summary>
    internal static string? RefusalText(string command, string? reason)
    {
        if (reason?.StartsWith("Destructive Git deletion", StringComparison.Ordinal) != true)
            return reason;
        try
        {
            return Runs(command, RemovesWorktree).Found ? WorktreeRemovalReason : reason;
        }
        catch (RegexMatchTimeoutException)
        {
            return reason;
        }
    }

    private static bool RemovesWorktree(IReadOnlyList<string> words) =>
        DestructiveGitCall(words) && words.Zip(words.Skip(1)).Any(pair => pair is ("worktree", "remove"));
}
