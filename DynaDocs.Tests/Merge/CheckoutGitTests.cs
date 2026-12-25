namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using DynaDocs.Utils;
using DynaDocs.Tests.Integration;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// What the checkout's own git brings to <c>dydo merge</c>: its leftovers change no answer, and a git that cannot merge there is a
/// tool error that says why and what to do, never a conflict the captain is sent to resolve.
/// </summary>
[Collection("Integration")]
public sealed class CheckoutGitTests : IDisposable
{
    private readonly RealMerge _m = new("git@github.com:acme/widgets.git");
    private readonly string? _path = Environment.GetEnvironmentVariable("PATH");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("PATH", _path);
        _m.Dispose();
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a leftover .git/info/grafts showed the target holding a commit it lacks, and an unreviewed merge passed as a sync")]
    [Trait("Job", "trap: DYD-3844 (a leftover .git/info/grafts showed the target holding a commit it lacks, and an unreviewed merge passed as a sync)")]
    public void ALeftoverGraftsFile_ChangesNoAnswer()
    {
        _m.Diverge();
        _m.Reviewed = _m.Head;
        _m.Run("switch", "-c", "other", _m.Base);
        var other = _m.Commit("unreviewed work", ("other.txt", "other\n"));
        var merge = _m.MergeInto("ticket", "other");
        var before = _m.Merge(dryRun: true);
        var info = Directory.CreateDirectory(Path.Combine(_m.Scenario.Root, ".git", "info")).FullName;
        File.WriteAllText(Path.Combine(info, "grafts"), $"{_m.Tip} {_m.Base} {other}\n");

        var after = _m.Merge(dryRun: true);

        Assert.True(after.Exit == 1, $"exit {after.Exit}, expected 1: {after.Stdout}{after.Stderr}");
        Assert.Contains($"{merge[..12]} merges {other[..12]}, which {Target} does not contain", after.Stderr);
        Assert.Equal(before, after);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a merge that lacks a file in a partial clone is a tool error, not a conflict, and the printed command cures it"), Trap("a git that could not merge would be told apart from a conflict by nothing")]
    [Trait("Job", "contract: 4.0.0 spec R23 (a merge that lacks a file in a partial clone is a tool error, not a conflict, and the printed command cures it); trap: DYD-3857")]
    public void APartialClone_IsNamedWithItsCure()
    {
        _m.CommitOn(Target, "target edit", ("shared.txt", "ONE\ntwo\nthree\n"));
        _m.CommitOn("ticket", "ticket edit", ("shared.txt", "one\ntwo\nTHREE\n"));
        BecomePartial();

        var (exit, stdout, stderr) = _m.Merge(dryRun: true);

        Assert.True(exit == 2, $"exit {exit}, expected 2: {stdout}{stderr}");
        Assert.StartsWith($"error: git could not merge {_m.Tip[..12]} and {_m.Head[..12]}: {_m.Scenario.Root} is a partial clone", stderr, StringComparison.Ordinal);
        Assert.Contains("this run merged nothing - run git fetch --refetch --no-filter origin and rerun: ", stderr);

        _m.Run("fetch", "--refetch", "--no-filter", "origin");
        var rerun = _m.Merge(dryRun: true);
        Assert.True(rerun.Exit == 0, rerun.Stderr);
    }

    // The checkout's repository gives way to a blobless clone of itself, whose origin is a copy on this disk behind an SSH URL.
    private void BecomePartial()
    {
        var root = _m.Scenario.Root;
        var (tip, head) = (_m.Tip, _m.Head);
        var origin = Path.Combine(_m.Scenario.Scratch("origin"), "origin.git");
        _m.Run("clone", "--bare", "--quiet", root, origin);
        PushedRepository.Git(origin, "config", "uploadpack.allowFilter", "true");
        PushedRepository.Git(origin, "config", "uploadpack.allowAnySHA1InWant", "true");
        var script = Path.Combine(_m.Scenario.Scratch("ssh"), "ssh.sh");
        File.WriteAllText(script, $"exec git upload-pack '{origin.Replace('\\', '/')}'\n");
        var partial = Path.Combine(_m.Scenario.Scratch("partial"), "clone");
        _m.Run("clone", "--quiet", "--no-checkout", "--filter=blob:none", "--config", $"core.sshCommand=sh '{script.Replace('\\', '/')}'",
            _m.Run("remote", "get-url", "origin"), partial);
        Directory.Move(Path.Combine(root, ".git"), Path.Combine(_m.Scenario.Scratch("whole"), "repository"));
        Directory.Move(Path.Combine(partial, ".git"), Path.Combine(root, ".git"));
        _m.Run("update-ref", $"refs/heads/{Target}", tip);
        _m.Run("update-ref", "refs/heads/ticket", head);
    }

    // A git before 2.38 answers merge-tree --write-tree with its usage and exit 129.
    [SkippableTheory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a git too old to merge is a tool error that names its version and the one needed")]
    [Trait("Job", "edge: DYD-3857 (a git too old to merge is a tool error that names its version and the one needed)")]
    [InlineData("2.34.1", true)]
    [InlineData("2.37.0.windows.1", true)]
    [InlineData("2.38.0", false)]
    public void AGitThatCannotMerge_IsNamedWhenItIsTooOld(string version, bool tooOld)
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("The stand-in git is a POSIX script.");
        _m.Diverge();
        var git = Path.Combine(_m.Scenario.Scratch("programs"), "git");
        File.WriteAllText(git, $"#!/bin/sh\n[ \"$1\" = version ] && {{ echo 'git version {version}'; exit; }}\n"
            + $"[ \"$1\" = merge-tree ] && {{ echo 'usage: git merge-tree' >&2; exit 129; }}\nexec '{InstalledProgram.Find("git")}' \"$@\"\n");
        File.SetUnixFileMode(git, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Environment.SetEnvironmentVariable("PATH", Path.GetDirectoryName(git) + ":" + _path);

        var (exit, stdout, stderr) = _m.Merge(dryRun: true);

        Assert.True(exit == 2, $"exit {exit}, expected 2: {stdout}{stderr}");
        var merge = $"error: git could not merge {_m.Tip[..12]} and {_m.Head[..12]}";
        Assert.Equal(tooOld
            ? $"{merge}: this is git {version[..4]}, and dydo merge needs git 2.38 or newer; this run merged nothing - update git and rerun"
            : $"{merge}; this run merged nothing: usage: git merge-tree", stderr.Trim());
    }
}
