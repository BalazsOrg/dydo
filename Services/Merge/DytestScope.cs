namespace DynaDocs.Services.Merge;

using static DytestCoverage;

/// <summary>
/// What of a PR DYTEST covers, by the profile on the target and the one in the combined tree. A change that leaves the
/// covered files, by the profile or by moving the file, is refused here: DYTEST would not check it, and nothing else would say so.
/// </summary>
internal sealed record DytestScope(DytestCoverage Coverage, IReadOnlyList<string> Covered, IReadOnlyList<string> Removed, int Others)
{
    private const int Named = 5;

    /// <exception cref="MergeStop">What DYTEST covers cannot be told, or the PR takes its own change out of it.</exception>
    public static DytestScope Of(MergedChange merged, string? targetProfile)
    {
        var kept = merged.Files.Where(file => file.Status != "D").Select(file => file.Path).ToList();
        var now = Now(merged, kept);
        var before = Before(targetProfile, kept.Where(path => Measures(path) && !now.Covers(path)));
        if (kept.Where(path => before.Covers(path) && !now.Covers(path)).ToList() is { Count: > 0 } unlisted)
            throw MergeStop.Refused($"the PR changes {List(unlisted)} and takes it off what {ProfileName} has DYTEST check; "
                + "change the profile in a PR of its own, and merge that one first");
        var removed = merged.Files.Where(file => file.Status == "D" && before.Covers(file.Path)).Select(file => file.Path).ToList();
        if (removed.Select(path => (From: path, To: MovedTo(merged, path, now))).FirstOrDefault(move => move.To != null) is { To: { } to } moved)
            throw MergeStop.Refused($"the PR moves {moved.From} to {to}, which {ProfileName} does not have DYTEST check; list {to} in this PR, "
                + $"or take {moved.From} off the list in a PR of its own first");
        var covered = kept.Where(now.Covers).ToList();
        return new DytestScope(now, covered, removed, merged.Files.Count - covered.Count - removed.Count);
    }

    public static string List(IReadOnlyList<string> paths) =>
        string.Join(", ", paths.Take(Named)) + (paths.Count > Named ? $" and {paths.Count - Named} more" : "");

    // git's own reading of the move, or, where the file changed too much for that, a new file of the same name.
    private static string? MovedTo(MergedChange merged, string from, DytestCoverage now) =>
        merged.Moves.Where(move => move.From == from).Select(move => move.To)
            .Concat(merged.Files.Where(file => file.Status == "A" && Path.GetFileName(file.Path) == Path.GetFileName(from)).Select(file => file.Path))
            .FirstOrDefault(to => Measures(to) && !now.Covers(to));

    // A profile nobody can read stops a PR it could matter to: one that changes source, or the profile itself.
    private static DytestCoverage Now(MergedChange merged, List<string> kept)
    {
        try
        {
            return Read(merged.Profile);
        }
        catch (InvalidDataException error)
        {
            return kept.Exists(path => Measures(path) || path == ProfileName)
                ? throw MergeStop.Refused($"{ProfileName} in the combined tree cannot be read, so what DYTEST covers is unknown: {error.Message}; correct it in this PR")
                : Unread($"{ProfileName} cannot be read ({error.Message}), and the PR changes no source");
        }
    }

    // The PR that only repairs the target's profile has to land; one that also changes source now off the list might be hiding it.
    private static DytestCoverage Before(string? targetProfile, IEnumerable<string> uncovered)
    {
        try
        {
            return Read(targetProfile);
        }
        catch (InvalidDataException error)
        {
            return uncovered.ToList() is { Count: > 0 } changed
                ? throw MergeStop.Refused($"the PR changes {List(changed)}, and {ProfileName} on the target cannot be read, so whether DYTEST checked it there is unknown: "
                    + $"{error.Message}; repair the profile in a PR of its own, and merge that one first")
                : Unread("");
        }
    }
}
