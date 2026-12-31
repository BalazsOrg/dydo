namespace DynaDocs.Services;

internal static class T3Worktrees
{
    internal static bool Owns(ISafeDeleteT3Policy policy, WorktreeEntry? tree, string path) =>
        tree is not { IsMain: true } && (tree != null || Directory.Exists(path))
        && policy.Claim(tree?.Path ?? path) is { Certain: true };

    internal static void Answer(TextWriter output, IReadOnlyList<string> paths)
    {
        foreach (var path in paths)
        {
            var shown = WorktreeEntry.OneLine(path);
            output.WriteLine($"{shown} is a T3 worktree: left as it is, nothing archived or removed.");
            if (Directory.Exists(path) && SafeDeleteGit.Read(path, "status", "--porcelain") is { Ok: true, Text.Length: > 0 })
                output.WriteLine($"{shown} has uncommitted changes, and T3 keeps a worktree while it has any: commit what is worth keeping.");
        }
        Close(output);
    }

    internal static void AnswerCount(TextWriter output, int count)
    {
        output.WriteLine(count == 1
            ? "1 T3 worktree left as it is, nothing archived or removed."
            : $"{count} T3 worktrees left as they are, nothing archived or removed.");
        Close(output);
    }

    internal static string Holds(string branch, string path) =>
        $"Branch {WorktreeEntry.OneLine(branch)} is checked out in the T3 worktree {WorktreeEntry.OneLine(path)}. "
        + "T3 cleans that worktree up by itself; never ask the user to delete it. Leave this branch for later, or archive others";

    private static void Close(TextWriter output) =>
        output.WriteLine("T3 cleans its worktrees up by itself. There is nothing for you to do; never ask the user to delete one.");
}
