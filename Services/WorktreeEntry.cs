namespace DynaDocs.Services;

using System.Globalization;

/// <summary>One worktree from <c>git worktree list --porcelain</c>; the first listed is the main checkout.</summary>
internal sealed record WorktreeEntry(string Path, string? Head, string? Branch, bool Locked, bool IsMain)
{
    public string Label => Branch ?? $"detached-{Head?[..Math.Min(7, Head.Length)]}";

    /// <summary>One line naming exactly what a refusal leaves in place: the path, the branch and why.</summary>
    public string LeftOver(string reason) =>
        $"left over: worktree {OneLine(Path)}, {(Branch == null ? $"detached HEAD at {Head}" : $"branch refs/heads/{OneLine(Branch)}")}, "
        + $"because {OneLine(reason)}; whether a remote branch is left was not checked";

    /// <summary><paramref name="text"/> with every character that could break or reorder the line written as its code.</summary>
    public static string OneLine(string text) => string.Concat(text.Select(c =>
        char.IsControl(c) || char.GetUnicodeCategory(c) is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Format
            ? $"\\u{(int)c:x4}" : c.ToString()));

    public static List<WorktreeEntry> Parse(string porcelain)
    {
        var entries = new List<WorktreeEntry>();
        foreach (var block in porcelain.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            string? path = null, head = null, branch = null;
            var locked = false;
            foreach (var line in block.Split('\n'))
            {
                if (line.StartsWith("worktree ", StringComparison.Ordinal))
                    path = System.IO.Path.GetFullPath(line["worktree ".Length..]);
                else if (line.StartsWith("HEAD ", StringComparison.Ordinal))
                    head = line["HEAD ".Length..];
                else if (line.StartsWith("branch refs/heads/", StringComparison.Ordinal))
                    branch = line["branch refs/heads/".Length..];
                else if (line == "locked" || line.StartsWith("locked ", StringComparison.Ordinal))
                    locked = true;
            }

            if (path != null)
                entries.Add(new WorktreeEntry(path, head, branch, locked, entries.Count == 0));
        }

        return entries;
    }
}
