namespace DynaDocs.Services;

using DynaDocs.Utils;

internal sealed class CommitHolders(string directory, IReadOnlyCollection<string> leaving, string? originDefault)
{
    public IReadOnlyList<string> Unheld(IEnumerable<string> commits)
    {
        var asked = commits.Where(RefLog.Named).Distinct().ToList();
        if (asked.Count == 0)
            return [];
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

    private IEnumerable<string> Excluded(string space, Func<string, bool> goes) =>
        RefLog.Lines(directory, "for-each-ref", "--format=%(refname) %(symref)", space).Select(line => line.Split(' ', 2))
            .Where(line => line.Length > 1 || goes(line[0][space.Length..])).Select(line => $"--exclude={line[0][space.Length..]}");
}
