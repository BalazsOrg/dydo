namespace DynaDocs.Tests.Machine.Clean;

using DynaDocs.Commands;
using DynaDocs.Services;
using static CleanCase;

/// <summary>
/// <c>dydo archive clean</c> removes only this repository's own, unlocked worktree: not whatever took its place at the
/// path, and not one that was locked while the run was busy (dydo-commands-archive-clean.md, dydo archive clean).
/// </summary>
[Collection("Integration")]
public sealed class CleanIdentityTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    // The worktree was moved by hand, so git still has it registered at the path something else now has.
    [Theory]
    [InlineData("a clean clone")]
    [InlineData("a clone with changes")]
    [InlineData("a plain folder")]
    [InlineData("a plain folder inside the main checkout")]
    [InlineData("another repository's worktree")]
    [InlineData("another worktree of this repository")]
    [InlineData("a link to where it moved")]
    [InlineData("a file")]
    [Trait("Job", "trap: DYD-4847 archive clean deleted an independent clone at the path of a worktree that had been moved, with commits nothing else held; whatever took the place is skipped, by name, by --all, in a dry run and by the former dydo clean, and the registration and branch stay")]
    public void WhatTookTheWorktreesPlace_IsKept(string place)
    {
        var tree = _case.AddWorktree("topic", place.EndsWith("main checkout", StringComparison.Ordinal) ? null : Path.Combine(_case.Root, "topic"));
        var moved = Path.Combine(_case.Root, "moved");
        Directory.Move(tree, moved);
        Occupy(tree, place, moved);
        var before = State(tree);

        var dry = _case.Clean("--dry-run", tree);
        var dryAll = _case.Clean("--dry-run", "--all");
        var named = _case.Clean(tree);
        var branch = _case.Clean("topic");
        var former = DydoCli.Run("clean", tree);
        var all = _case.Clean("--all");

        Assert.All(new[] { dry, named, branch, former }, run => Assert.True(run.Code == 2, $"exit {run.Code}, expected 2\n{run.Stdout}{run.Stderr}"));
        Assert.Equal((0, 0), (dryAll.Code, all.Code));
        // Another worktree there has a line of its own under --all.
        var line = named.Stdout.Split('\n')[0].TrimEnd();
        Assert.StartsWith($"skipped {tree}: ", line);
        Assert.Contains("git worktree repair", line);
        Assert.EndsWith("branch topic kept (worktree not removed)", line);
        Assert.All(new[] { dry, dryAll, branch, former, all }, run => Assert.Contains(line, run.Stdout));
        Assert.Equal(before, State(tree));
        Assert.Empty(_case.ArchiveEntries());
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, once git worktree repair names where the worktree is, as the skip advises, it is cleaned there and the folder at its old path stays")]
    public void AfterTheAdvisedRepair_TheMovedWorktreeIsCleaned_AndTheCloneStays()
    {
        var tree = _case.AddWorktree("topic", Path.Combine(_case.Root, "topic"));
        var moved = Path.Combine(_case.Root, "moved");
        Directory.Move(tree, moved);
        Occupy(tree, "a clean clone", moved);
        var clone = Files(tree);

        Git(_case.Main, "worktree", "repair", moved);
        var (code, stdout, stderr) = _case.Clean("topic");

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(moved));
        Assert.Equal(clone, Files(tree));
    }

    // The twin: a folder reached through a link further up is still the worktree git registered there.
    [Fact]
    [Trait("Job", "trap: DYD-4847 a check that only compares paths would refuse a worktree whose parent folder was moved and linked back, which is still this repository's")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AWorktreeWhoseParentIsLinkedBack_IsStillCleaned()
    {
        var trees = Path.Combine(_case.Root, "trees");
        var tree = _case.AddWorktree("topic", Path.Combine(trees, "topic"));
        Write(tree, "notes.txt", "draft\n");
        Directory.Move(trees, trees + "-moved");
        Directory.CreateSymbolicLink(trees, trees + "-moved");

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(Path.Combine(trees + "-moved", "topic")));
        Assert.DoesNotContain("branch refs/heads/topic", Git(_case.Main, "worktree", "list", "--porcelain").Text);
        Assert.Single(_case.ArchiveEntries());
    }

    // The first worktree's checkpoint stands for its fetch and the rest of its work, which can take minutes.
    [Theory]
    [InlineData("locked", "it is locked")]
    [InlineData("replaced by a clone", "git worktree repair")]
    [Trait("Job", "trap: DYD-4848 archive clean removed a worktree locked while an earlier one was cleaned, deleted its branch and left a registration with a zero HEAD; it goes by what is true when it gets to a worktree")]
    public void WhatHappensDuringAnEarlierWorktreesWork_Counts(string change, string reason)
    {
        var first = _case.AddWorktree("first");
        var second = _case.AddWorktree("second");
        Write(second, "draft.txt", "work in progress\n");
        var state = "";

        var (code, stdout) = CleanAt("before-clean-delete", ["first", "second"], () =>
        {
            Change(second, change);
            state = State(second, "refs/heads/second");
        });

        Assert.True(code == 2, stdout);
        Assert.False(Directory.Exists(first));
        Assert.StartsWith($"skipped {second}: ", LineFor(stdout, second));
        Assert.Contains(reason, LineFor(stdout, second));
        Assert.Equal(state, State(second, "refs/heads/second"));
        Assert.Empty(_case.ArchiveEntries());
    }

    [Theory]
    [InlineData("locked", "it is locked")]
    [InlineData("replaced by a clone", "git worktree repair")]
    [InlineData("holds a new worktree", "it contains another worktree")]
    [Trait("Job", "trap: DYD-4847, DYD-4848 what archive clean had read of a worktree was not read again before the removal; one locked, replaced or given a worktree inside while its work was archived is kept, and the line names the entry")]
    public void WhatHappensWhileItsWorkIsArchived_KeepsIt(string change, string reason)
    {
        var tree = _case.AddWorktree("topic");
        Write(tree, "draft.txt", "work in progress\n");
        var state = "";

        var (code, stdout) = CleanAt("before-clean-delete", ["topic"], () =>
        {
            Change(tree, change);
            state = State(tree);
        });

        Assert.True(code == 2, stdout);
        var line = stdout.Split('\n')[0];
        Assert.StartsWith($"skipped {tree}: ", line);
        Assert.Contains(reason, line);
        Assert.Contains($"; its work so far is archived in {Assert.Single(_case.ArchiveEntries())}; branch topic kept", line);
        Assert.Equal(state, State(tree));
    }

    // git takes the lock in between dydo's last look and the removal, so only git can refuse.
    [SkippableFact]
    [Trait("Job", "trap: DYD-4848 archive clean deleted the folder itself after git worktree remove refused; a refusal keeps the folder, links in it included, the registration and the branch")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void WhenGitRefusesTheRemoval_NothingGoes()
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that stands in is a Unix shell script.");
        var tree = _case.AddWorktree("topic");
        Write(tree, "draft.txt", "work in progress\n");
        File.CreateSymbolicLink(Path.Combine(tree, "link"), "/nowhere");
        AtTheRemoval($"\"$real\" worktree lock --reason editing '{tree}'");

        var (code, stdout, _) = _case.Clean("topic");

        Assert.True(code == 2, stdout);
        var line = LineFor(stdout, tree);
        Assert.StartsWith($"failed {tree}: git did not remove it: ", line);
        Assert.Contains("editing", line);
        Assert.EndsWith("branch topic kept (worktree not removed, or only in part)", line);
        Assert.Equal("work in progress\n", File.ReadAllText(Path.Combine(tree, "draft.txt")));
        Assert.Equal("/nowhere", new FileInfo(Path.Combine(tree, "link")).LinkTarget);
        Assert.Equal("refs/heads/topic", Git(tree, "symbolic-ref", "HEAD").Text.Trim());
        Assert.True(_case.HasBranch("topic"));
    }

    // git drops its record even when it could not delete the whole folder, as with paths past 260 characters on Windows.
    [SkippableTheory]
    [InlineData("the rest of the folder", 0)]
    [InlineData("a clone that took its place", 2)]
    [InlineData("a folder made anew after git removed it", 0)]
    [InlineData("a folder made anew after somebody else removed it", 2)]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, when git took the worktree off its list but could not delete the whole folder, dydo deletes the rest; trap: DYD-4847 it deleted whatever was at the path then")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void WhatIsAtThePathAfterGitsRemoval_GoesOnlyWhenItIsTheRest(string what, int expected)
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that stands in is a Unix shell script.");
        var tree = _case.AddWorktree("topic");
        var record = Git(tree, "rev-parse", "--absolute-git-dir").Text.Trim();
        AtTheRemoval(what switch
        {
            "the rest of the folder" => $"rm -r '{record}'; echo \"error: failed to delete '{tree}': Filename too long\" >&2; exit 255",
            "a clone that took its place" => $"rm -r '{record}'; mv '{tree}' '{tree}-moved'; \"$real\" clone -q '{_case.Origin}' '{tree}'; exit 255",
            "a folder made anew after git removed it" => $"\"$real\" \"$@\"; mkdir '{tree}'; echo mine > '{tree}/new.txt'; exit 0",
            _ => $"\"$real\" \"$@\"; mkdir '{tree}'; echo mine > '{tree}/new.txt'",
        });

        var (code, stdout, stderr) = _case.Clean("topic");

        Assert.True(code == expected, $"exit {code}, expected {expected}\n{stdout}{stderr}");
        Assert.Equal(what != "the rest of the folder", Directory.Exists(tree));
        Assert.Equal(expected != 0, _case.HasBranch("topic"));
        if (what.StartsWith("a folder", StringComparison.Ordinal))
            Assert.Equal("mine\n", File.ReadAllText(Path.Combine(tree, "new.txt")));
    }

    // The folder that holds the worktree is read-only, so git empties the worktree but cannot take its folder away.
    [SkippableFact]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a removal that git began and nobody could finish is failed, says so, and keeps the branch")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void ARemovalThatCannotBeFinished_IsFailed_AndKeepsTheBranch()
    {
        Skip.If(OperatingSystem.IsWindows() || Environment.UserName == "root", "Neither Windows nor root is stopped by a read-only folder.");
        var trees = _case.Machine.Folder("trees");
        var tree = _case.AddWorktree("topic", Path.Combine(trees, "topic"));
        Write(tree, "draft.txt", "work in progress\n");
        File.SetUnixFileMode(trees, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        var (code, stdout, _) = _case.Clean("topic");
        File.SetUnixFileMode(trees, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        Assert.True(code == 2, stdout);
        Assert.StartsWith($"failed {tree}: it could not be removed completely: ", LineFor(stdout, tree));
        Assert.EndsWith($"; all its work is archived in {Assert.Single(_case.ArchiveEntries())}; branch topic kept (worktree not removed, or only in part)", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("topic"));
    }

    // Forced, since git checks a branch out twice only then. git branch -d refuses such a branch; dydo's own fallback has to as well.
    [Fact]
    [Trait("Job", "trap: DYD-4848 archive clean deleted a branch that had been checked out in another worktree meanwhile, which left that one with a zero HEAD")]
    public void ABranchCheckedOutElsewhereMeanwhile_IsKept()
    {
        var tree = _case.AddWorktree("topic");
        var other = Path.Combine(_case.Root, "other");

        var (code, stdout) = CleanAt("before-clean-delete", ["topic"], () => Git(_case.Main, "worktree", "add", "-q", "--force", other, "topic"));

        Assert.True(code == 0, stdout);
        Assert.False(Directory.Exists(tree));
        Assert.Contains("branch topic kept (another worktree has it checked out)", LineFor(stdout, tree));
        Assert.Equal(_case.Tip("master"), Git(other, "rev-parse", "HEAD").Text.Trim());
    }

    [Theory]
    [InlineData("locked")]
    [InlineData("replaced by a clone")]
    [Trait("Job", "trap: DYD-4847, DYD-4848 a refused dydo archive restore deleted the worktree it had made by its path, and then its branch, whatever had happened to it meanwhile")]
    public void ARefusedRestore_LeavesAWorktreeThatIsNoLongerItsOwnToRemove(string change)
    {
        var tree = _case.AddWorktree("topic");
        CommitFile(tree, "topic.txt", "unmerged\n");
        Write(tree, "draft.txt", "work in progress\n");
        Assert.Equal(0, _case.Clean("topic").Code);
        Git(_case.Main, "branch", "-q", "-D", "topic");
        var entry = Path.GetFileName(Assert.Single(_case.ArchiveEntries()));
        var state = "";

        var (code, output) = At("before-reconstruct", ["restore", entry], () =>
        {
            Change(tree, change);
            state = State(tree);
            throw new IOException("No space left on device");
        });

        Assert.True(code == 2, output);
        Assert.Contains($"could not be removed again: worktree {tree}", output);
        Assert.Equal(state, State(tree));
    }

    private void Occupy(string path, string place, string moved)
    {
        switch (place)
        {
            case "a clean clone" or "a clone with changes":
                Git(_case.Root, "clone", "-q", "-b", "topic", _case.Main, path);
                Git(path, "config", "user.name", "Test");
                Git(path, "config", "user.email", "test@example.com");
                Git(path, "switch", "-q", "-c", "experiment");
                CommitFile(path, "notes.txt", "independent local change\n");
                Git(path, "switch", "-q", "topic");
                if (place == "a clone with changes")
                    Write(path, "draft.txt", "not committed\n");
                break;
            case "another repository's worktree":
                var other = Path.Combine(_case.Root, "other");
                Git(_case.Root, "clone", "-q", _case.Main, other);
                Git(other, "worktree", "add", "-q", "-b", "topic", path);
                break;
            case "another worktree of this repository":
                Directory.Move(_case.AddWorktree("second", Path.Combine(_case.Root, "second")), path);
                Write(path, "draft.txt", "the second's\n");
                break;
            case "a link to where it moved":
                Directory.CreateSymbolicLink(path, moved);
                break;
            case "a file":
                File.WriteAllText(path, "mine\n");
                break;
            default:
                Write(path, "notes.txt", "mine\n");
                break;
        }
    }

    private void Change(string tree, string change)
    {
        switch (change)
        {
            case "locked":
                Git(_case.Main, "worktree", "lock", "--reason", "editing", tree);
                break;
            case "holds a new worktree":
                Git(_case.Main, "worktree", "add", "-q", "-b", "inner", Path.Combine(tree, ".claude", "worktrees", "inner"));
                break;
            default:
                Directory.Move(tree, tree + "-moved");
                Git(_case.Root, "clone", "-q", _case.Origin, tree);
                break;
        }
    }

    /// <summary>What must not change: the files at the path, git's inner ones included, the registrations and the branches.</summary>
    private string State(string path, string refs = "refs/heads") => string.Join("\n--\n", Files(path),
        string.Join("\n", Git(_case.Main, "worktree", "list", "--porcelain").Text.Split("\n\n").Where(entry => refs == "refs/heads" || entry.Contains(refs, StringComparison.Ordinal))),
        Git(_case.Main, "for-each-ref", refs).Text);

    private static string Files(string path) => !Directory.Exists(path) ? File.ReadAllText(path)
        : new DirectoryInfo(path).LinkTarget + "\n" + string.Join("\n", Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal).Select(file => $"{file} {Convert.ToBase64String(File.ReadAllBytes(file))}"));

    // A git on PATH that runs the action once, just before the removal, and otherwise is the machine's own.
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private void AtTheRemoval(string action)
    {
        var bin = _case.Machine.Folder("bin");
        var script = Path.Combine(bin, "git");
        File.WriteAllText(script, $"#!/bin/sh\nreal='{Utils.InstalledProgram.Require("git")}'\ncase \" $* \" in *\" worktree remove \"*) [ -e '{script}.ran' ] || {{ touch '{script}.ran'; {action}; }} ;; esac\nexec \"$real\" \"$@\"\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        _case.Machine.Set("PATH", bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
    }

    private (int Code, string Stdout) CleanAt(string step, string[] targets, Action action) => At(step, ["clean", .. targets], action);

    private (int Code, string Stdout) At(string step, string[] args, Action action)
    {
        var done = false;
        var dependencies = new SafeDeleteDependencies
        {
            Checkpoint = name =>
            {
                if (name != step || done)
                    return;
                done = true;
                action();
            },
        };
        var (code, stdout, _) = ConsoleCapture.All(() => CliParsing.Parse(ArchiveCommand.Create(_case.Main, dependencies, Console.Out), args).Invoke());
        Assert.True(done, $"the run never reached {step}: {stdout}");
        return (code, stdout);
    }
}
