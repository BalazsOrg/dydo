namespace DynaDocs.Services.Merge;

using static DytestCoverage;

internal sealed record DytestScope(DytestCoverage Coverage, IReadOnlyList<string> Covered, IReadOnlyList<string> Gone, int Others)
{
    private const int Named = 5;
    private const string InAnotherPr = "in a PR of its own, and merge that one first";

    public static DytestScope Of(MergedChange merged, string? targetProfile)
    {
        var kept = merged.Files.Where(file => file.Status != "D").Select(file => file.Path).ToList();
        var now = Now(merged, targetProfile, kept);
        var before = Before(targetProfile, kept.Where(path => Measures(path) && !now.Covers(path)));
        if (kept.Where(path => before.Covers(path) && !now.Covers(path)).ToList() is { Count: > 0 } unlisted)
            throw MergeStop.Refused($"the PR changes {List(unlisted)} and takes it off what {ProfileName} has DYTEST check; "
                + $"change the profile {InAnotherPr}");

        var gone = merged.Files.Where(file => file.Status == "D" && before.Covers(file.Path)).Select(file => file.Path).ToList();
        var added = merged.Files.Where(file => file.Status == "A" && Measures(file.Path) && !now.Covers(file.Path) && !now.IsTest(file.Path))
            .Select(file => file.Path).ToList();
        if (gone.Count > 0 && added.Count > 0)
            throw MergeStop.Refused($"the PR takes away {List(gone)}, which DYTEST checked, and adds {List(added)}, which {ProfileName} does not have it check, "
                + "so checked code may have moved out of its sight; list the added source in this PR, or add it in a PR of its own");

        var covered = kept.Where(now.Covers).ToList();
        return new DytestScope(now, covered, gone, merged.Files.Count - covered.Count - gone.Count);
    }

    public static string List(IReadOnlyList<string> paths) =>
        string.Join(", ", paths.Take(Named)) + (paths.Count > Named ? $" and {paths.Count - Named} more" : "");

    private static DytestCoverage Now(MergedChange merged, string? targetProfile, List<string> kept)
    {
        if (TryRead(merged.Profile, out var error) is { } now)
            return now;
        var source = kept.Exists(Measures);
        if (!source && !kept.Contains(ProfileName))
            return Unread($"{ProfileName} cannot be read ({error}), and the PR changes no source");
        var way = source && TryRead(targetProfile, out _) == null ? $"repair the profile {InAnotherPr}" : "correct it in this PR";
        throw MergeStop.Refused($"{ProfileName} in the combined tree cannot be read, so what DYTEST covers is unknown: {error}; {way}");
    }

    private static DytestCoverage Before(string? targetProfile, IEnumerable<string> uncovered)
    {
        if (TryRead(targetProfile, out var error) is { } before)
            return before;
        return uncovered.ToList() is { Count: > 0 } changed
            ? throw MergeStop.Refused($"the PR changes {List(changed)}, and {ProfileName} on the target cannot be read, so whether DYTEST checked it there is unknown: "
                + $"{error}; repair the profile {InAnotherPr}")
            : Unread("");
    }

    private static DytestCoverage? TryRead(string? profile, out string error)
    {
        try
        {
            error = "";
            return Read(profile);
        }
        catch (InvalidDataException unreadable)
        {
            error = unreadable.Message;
            return null;
        }
    }
}
