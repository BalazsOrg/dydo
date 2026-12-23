namespace DynaDocs.Tests.Merge;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using static MergeScenario;

/// <summary>
/// Work that landed, was reverted on the target and comes again (4.0.0 spec R22, DR 065 §14), on real commits. git
/// counts it as merged, so a clean merge of the repair alone leaves it out and says nothing: <c>dydo merge</c> refuses
/// until the branch holds a commit that undoes the revert. The way out is the refusal's own commands, run as printed.
/// </summary>
public abstract partial class RevertedLandingCase : IDisposable
{
    protected const string Original = "one\nTICKET\nthree\n";
    private protected readonly RealMerge _m = new();
    protected readonly string _work;
    protected readonly string _landed;

    protected RevertedLandingCase()
    {
        _m.CommitOn(Target, "target work", ("target.txt", "target\n"));
        _m.CommitOn("ticket", "ticket file", ("ticket.txt", "ticket\n"));
        _work = _m.CommitOn("ticket", "ticket line", ("shared.txt", Original));
        _landed = Land("ticket", _m.HeadRef);
    }

    public void Dispose()
    {
        _m.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Lands a branch as it is, with the subject <c>dydo merge</c> gives.</summary>
    protected string Land(string branch, string name)
    {
        _m.Run("switch", Target);
        _m.Run("merge", "--no-ff", "-m", $"Merge pull request #6 from acme/{name}", branch);
        return _m.Tip;
    }

    protected string Revert(string commit, string branch = Target)
    {
        _m.Run("switch", branch);
        _m.Run(["revert", "--no-edit", .. _m.Run("rev-parse", commit + "^@").Contains('\n') ? ["-m", "1"] : Array.Empty<string>(), commit]);
        return _m.Run("rev-parse", "HEAD");
    }

    protected string Repair() => _m.CommitOn("ticket", "repair", ("repair.txt", "repair\n"));

    protected string Amend(string message)
    {
        _m.Run("commit", "--amend", "-m", message);
        return _m.Run("rev-parse", "HEAD");
    }

    /// <summary>The refusal, the same with and without <c>--dry-run</c>, that names these commits as left out and these as the reverts.</summary>
    protected string AssertRefused(string[] leftOut, params string[] reverts)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.True((dry.Exit, real.Exit) == (1, 1), $"dry {dry}, real {real}");
        Assert.StartsWith($"refused: {Target} reverted commits this branch builds on, ", real.Stderr, StringComparison.Ordinal);
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.Equal(leftOut, NamedRegex().Matches(real.Stderr).Where(match => match.Groups[1].Value == "left out").Select(match => match.Groups[2].Value));
        Assert.Equal(reverts.Select(sha => sha[..12]), NamedRegex().Matches(real.Stderr).Where(match => match.Groups[1].Value == "reverted by").Select(match => match.Groups[2].Value.Split(' ')[0]));
        Assert.Empty(_m.GitHub.Writes);
        return real.Stderr;
    }

    protected void AssertAllLeftOut(params string[] reverts) =>
        AssertRefused([$"{_work[..12]} ticket line", $"{_m.Run("rev-parse", _work + "^")[..12]} ticket file"], reverts);

    protected void AssertMerges()
    {
        var (exit, _, stderr) = _m.Merge();
        Assert.True(exit == 0, stderr);
    }

    /// <summary>
    /// Runs every command the refusal prints, as printed, against an origin of its own that holds both branches; a merge
    /// that conflicts is resolved in <c>shared.txt</c> to the text. The ticket is then what the last command pushed.
    /// </summary>
    protected void FollowTheSteps(string? resolution = null)
    {
        var refusal = _m.Merge(dryRun: true).Stderr;
        var steps = StepsRegex().Matches(refusal).Select(match => match.Groups[1].Value.Split(' ')).ToList();
        Assert.True(steps.Count > 0, refusal);
        var url = _m.Run("remote", "get-url", "origin");
        var origin = Path.Combine(_m.Scenario.Root, ".git", "test-origin.git");
        _m.Run("init", "--bare", "--quiet", origin);
        _m.Run("remote", "set-url", "origin", origin);
        _m.Run("push", "--quiet", "--force", "origin", $"ticket:refs/heads/{_m.HeadRef}", Target);
        foreach (var step in steps)
        {
            if (GitRunner.Run(_m.Scenario.Root, step) is not { Ok: false } stopped)
                continue;
            Assert.True(step[0] == "merge" && resolution != null, $"git {string.Join(' ', step)}: {stopped.Text}{stopped.Error}\nof\n{refusal}");
            _m.Commit("resolve", ("shared.txt", resolution!));
        }
        _m.Run("fetch", "--quiet", "origin");
        _m.Run("branch", "-f", "ticket", $"origin/{_m.HeadRef}");
        _m.Run("remote", "set-url", "origin", url);
        _m.Reviewed = null;
    }

    protected void AssertLands(params string[] files)
    {
        AssertMerges();
        Assert.Empty(files.Except(_m.Run("ls-tree", "--name-only", _m.AutomaticTree()).Split('\n')));
    }

    protected string Lands(string path) => _m.Run("show", $"{_m.AutomaticTree()}:{path}");

    [GeneratedRegex("^(left out|reverted by): (.+?)\r?$", RegexOptions.Multiline)]
    private static partial Regex NamedRegex();

    [GeneratedRegex("^  git (.+?)\r?$", RegexOptions.Multiline)]
    private static partial Regex StepsRegex();
}
