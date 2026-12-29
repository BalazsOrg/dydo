namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// What still holds a commit when the whole run is over: the branches it does not delete, the tags, and
/// <paramref name="originDefault"/>, the copy of origin's default branch. A copy of any other branch of a remote goes when that
/// branch does, as after a merged pull request, so it holds nothing; nor does a branch or tag that is only another name for a ref.
/// </summary>
internal sealed class CommitHolders(string directory, IReadOnlyCollection<string> leaving, string? originDefault)
{
    /// <summary>
    /// Those of <paramref name="commits"/> that nothing holds, without the ones another of them reaches. One that git has
    /// already collected is left out.
    /// </summary>
    public IReadOnlyList<string> Unheld(IEnumerable<string> commits)
    {
        var asked = commits.Where(RefLog.Named).Distinct().ToList();
        if (asked.Count == 0)
            return [];
        // As written: git's garbage collection does not follow a replacement either.
        var walk = GitRunner.RunIsolated(directory, GitRunner.AsWritten(), ["rev-list", "--parents", "--ignore-missing", .. asked, "--not", .. Holders()]);
        if (!walk.Ok)
            throw new InvalidDataException($"git could not tell what holds its commits: {walk.ErrorLine}");
        var lost = walk.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line => line.Split(' ')).ToList();
        var reached = lost.SelectMany(line => line.Skip(1)).ToHashSet();
        return [.. lost.Select(line => line[0]).Where(commit => !reached.Contains(commit))];
    }

    private IEnumerable<string> Holders() =>
    [
        .. Excluded("refs/heads/", name => leaving.Any(branch => string.Equals(branch, name, PathContainment.Comparison))), "--branches",
        .. Excluded("refs/tags/", _ => false), "--tags",
        .. originDefault == null ? Array.Empty<string>() : [originDefault],
    ];

    // A ref name holds no character that rev-list would read as a pattern.
    private IEnumerable<string> Excluded(string space, Func<string, bool> goes) =>
        RefLog.Lines(directory, "for-each-ref", "--format=%(refname) %(symref)", space).Select(line => line.Split(' ', 2))
            .Where(line => line.Length > 1 || goes(line[0][space.Length..])).Select(line => $"--exclude={line[0][space.Length..]}");
}
