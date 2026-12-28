namespace DynaDocs.Services.Merge;

using static DytestCoverage;

/// <summary>
/// What of a PR DYTEST covers, by the profile on the target and the one in the combined tree. A change that takes code out of
/// what DYTEST checks is refused here, whether the profile drops the file or the file goes: nothing else would say so.
/// </summary>
internal sealed record DytestScope(DytestCoverage Coverage, IReadOnlyList<string> Covered, IReadOnlyList<string> Gone, int Others)
{
    private const int Named = 5;
    private const string InAnotherPr = "in a PR of its own, and merge that one first";

    /// <exception cref="MergeStop">What DYTEST covers cannot be told, or the PR takes code out of it.</exception>
    public static DytestScope Of(MergedChange merged, string? targetProfile)
    {
        var kept = merged.Files.Where(file => file.Status != "D").Select(file => file.Path).ToList();
        var now = Now(merged, targetProfile, kept);
        var before = Before(targetProfile, kept.Where(path => Measures(path) && !now.Covers(path)));
        if (kept.Where(path => before.Covers(path) && !now.Covers(path)).ToList() is { Count: > 0 } unlisted)
            throw MergeStop.Refused($"the PR changes {List(unlisted)} and takes it off what {ProfileName} has DYTEST check; "
                + $"change the profile {InAnotherPr}");

        // Nobody can tell a file that moved from one that went while another came, so no guess is made: neither passes unasked.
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

    // A profile nobody can read stops a PR it could matter to: one that changes source, or the profile itself.
    private static DytestCoverage Now(MergedChange merged, string? targetProfile, List<string> kept)
    {
        if (TryRead(merged.Profile, out var error) is { } now)
            return now;
        var source = kept.Exists(Measures);
        if (!source && !kept.Contains(ProfileName))
            return Unread($"{ProfileName} cannot be read ({error}), and the PR changes no source");
        // On a target whose profile is broken too, a PR that repairs it and changes source it does not list is still refused.
        var way = source && TryRead(targetProfile, out _) == null ? $"repair the profile {InAnotherPr}" : "correct it in this PR";
        throw MergeStop.Refused($"{ProfileName} in the combined tree cannot be read, so what DYTEST covers is unknown: {error}; {way}");
    }

    // The PR that only repairs the target's profile has to land; one that also changes source now off the list might be hiding it.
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
