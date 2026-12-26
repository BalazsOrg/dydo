namespace DynaDocs.Tests.Machine.Clean;

using DynaDocs.Commands;
using DynaDocs.Services;
using static CleanCase;

/// <summary>
/// <c>dydo archive clean</c> removes only the worktree it was asked for, unlocked and this repository's own: not whatever took
/// its place at the path, and not one that changed hands while the run was busy (dydo-commands-archive-clean.md, dydo archive clean).
/// The undoing of a refused restore keeps to the same rule: <see cref="RestoreIdentityTests"/>.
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
    [InlineData("a folder whose .git links to the worktree's")]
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
        var before = _case.State(tree);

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
        Assert.Equal(before, _case.State(tree));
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

    // Git then lists the other folder's files, or asks the other repository, and says nothing of what is really there.
    [Theory]
    [InlineData("core.worktree")]
    [InlineData("commondir")]
    [Trait("Job", "trap: DYD-4873 archive clean deleted a worktree's folder with a file nobody was told about, because git was set to read another folder or repository there; it is skipped, dry run included, and archive worktree refuses it too")]
    public void AWorktreeWhereGitReadsAnotherPlace_IsKept(string by)
    {
        var tree = _case.AddWorktree("topic");
        var other = Path.Combine(_case.Root, "other");
        Git(_case.Root, "clone", "-q", "-b", "topic", _case.Main, other);
        if (by == "commondir")
            File.WriteAllText(Path.Combine(Git(tree, "rev-parse", "--absolute-git-dir").Text.Trim(), "commondir"), Path.Combine(other, ".git") + "\n");
        else
        {
            Git(_case.Main, "config", "extensions.worktreeConfig", "true");
            Git(tree, "config", "--worktree", "core.worktree", other);
        }
        Write(tree, "important.txt", "only here\n");
        var before = Files(tree);

        var runs = new[] { _case.Clean("--dry-run", tree), _case.Clean(tree), DydoCli.Run("archive", "worktree", "--dry-run", tree) };

        Assert.All(runs, run => Assert.True(run.Code == 2 && run.Stdout.Contains("git reads another folder or repository there", StringComparison.Ordinal), $"exit {run.Code}\n{run.Stdout}"));
        Assert.Equal(before, Files(tree));
        Assert.True(_case.HasBranch("topic"));
        Assert.Contains("branch refs/heads/topic", Git(_case.Main, "worktree", "list", "--porcelain").Text);
    }

    // The folder that holds the worktree was moved and linked back, so git has it under a name that goes through a link.
    // The second link's ".." is the parent of where the first one leads, not of the first one.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [Trait("Job", "trap: DYD-4847, DYD-4864 a check that compares paths as they are written refuses a worktree below a linked folder, which is still this repository's, and does not see the locked worktree inside it, which went too")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AWorktreeBelowALinkedFolder_IsCleaned_UnlessItHoldsAnother(bool holdsAnother, bool byWayOfAnotherLink)
    {
        var trees = Path.Combine(_case.Root, "trees");
        var real = Path.Combine(Directory.CreateDirectory(Path.Combine(_case.Root, "base", "child")).Parent!.FullName, "real");
        var tree = _case.AddWorktree("topic", Path.Combine(trees, "topic"));
        Directory.Move(trees, real);
        Directory.CreateSymbolicLink(Path.Combine(_case.Root, "hop"), Path.Combine("base", "child"));
        Directory.CreateSymbolicLink(trees, byWayOfAnotherLink ? Path.Combine("hop", "..", "real") : real);
        if (holdsAnother)
        {
            var inner = _case.AddWorktree("inner", Path.Combine(real, "topic", "inner"));
            Git(_case.Main, "worktree", "lock", inner);
        }
        else
            Write(tree, "notes.txt", "draft\n");
        var before = _case.State(tree);

        var dry = _case.Clean("--dry-run", tree);
        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == dry.Code && code == (holdsAnother ? 2 : 0), dry.Stdout + stdout + stderr);
        if (holdsAnother)
        {
            Assert.Contains($"it contains another worktree, {Path.Combine(real, "topic", "inner")}", stdout);
            Assert.Equal(before, _case.State(tree));
            return;
        }
        Assert.False(Directory.Exists(Path.Combine(real, "topic")));
        Assert.DoesNotContain("branch refs/heads/topic", Git(_case.Main, "worktree", "list", "--porcelain").Text);
        Assert.Single(_case.ArchiveEntries());
    }

    // The first worktree's checkpoint stands for its fetch and the rest of its work, which can take minutes.
    [Theory]
    [InlineData("locked", "it is locked")]
    [InlineData("replaced by a clone", "git worktree repair")]
    [InlineData("replaced by another worktree on its branch", "it was moved or replaced while this ran")]
    [InlineData("moved away", "it was moved or replaced while this ran")]
    [InlineData("removed and added again", "it was moved or replaced while this ran")]
    [Trait("Job", "trap: DYD-4848, DYD-4863 archive clean removed a worktree that was locked or moved while an earlier one was cleaned, or whatever stood at its path by then, and its branch or registration with it; it goes by what is true when it gets to a worktree, and only for the one that was there when it began")]
    public void WhatHappensDuringAnEarlierWorktreesWork_Counts(string change, string reason)
    {
        var first = _case.AddWorktree("first");
        var second = _case.AddWorktree("second");
        Write(second, "draft.txt", "work in progress\n");
        var state = "";

        var (code, stdout) = _case.RunAt("before-clean-delete", ["clean", "first", "second"], () =>
        {
            _case.Change(second, change);
            state = _case.State(second, "refs/heads/second");
        });

        Assert.True(code == 2, stdout);
        Assert.False(Directory.Exists(first));
        Assert.StartsWith($"skipped {second}: ", LineFor(stdout, second));
        Assert.Contains(reason, LineFor(stdout, second));
        Assert.Equal(state, _case.State(second, "refs/heads/second"));
        Assert.Empty(_case.ArchiveEntries());
    }

    [Theory]
    [InlineData("locked", "it is locked")]
    [InlineData("replaced by a clone", "git worktree repair")]
    [InlineData("replaced by another worktree on its branch", "it was moved or replaced while this ran")]
    [InlineData("removed and added again", "it was moved or replaced while this ran")]
    [InlineData("given a worktree inside", "it contains another worktree")]
    [InlineData("given a clone inside", "it contains another Git repository, inside/")]
    [Trait("Job", "trap: DYD-4847, DYD-4848, DYD-4863, DYD-4866 archive clean deleted a worktree although something had happened to it since its work was archived; one that was locked, replaced or given a repository inside meanwhile is skipped, and the line names the entry")]
    public void WhatHappensWhileItsWorkIsArchived_KeepsIt(string change, string reason)
    {
        var tree = _case.AddWorktree("topic");
        Write(tree, "draft.txt", "work in progress\n");
        var state = "";

        var (code, stdout) = _case.RunAt("before-clean-delete", ["clean", "topic"], () =>
        {
            _case.Change(tree, change);
            state = _case.State(tree);
        });

        Assert.True(code == 2, stdout);
        var line = stdout.Split('\n')[0];
        Assert.StartsWith($"skipped {tree}: ", line);
        Assert.Contains(reason, line);
        Assert.Contains($"; its work so far is archived in {Assert.Single(_case.ArchiveEntries())}; branch topic kept", line);
        Assert.Equal(state, _case.State(tree));
    }

    // The second time, once the work is archived. Remotes can take minutes to answer.
    [SkippableTheory]
    [InlineData("a file in the clone")]
    [InlineData("another clone, in a folder git ignores")]
    [Trait("Job", "trap: DYD-4866 what somebody made in or beside a clone inside the worktree went when it was made while the clone's remote was being asked, since the clone had been looked at before that")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void WhatIsMadeWhileTheRemotesOfAnInnerCloneAreAsked_KeepsTheWorktree(string made)
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that stands in is a Unix shell script.");
        var tree = _case.AddWorktree("topic");
        Git(_case.Root, "clone", "-q", _case.Origin, Path.Combine(tree, "inside"));
        Write(tree, "node_modules/before.txt", "ignored\n");
        var important = Path.Combine(tree, made == "a file in the clone" ? "inside" : "node_modules/child", "important.txt");

        var (code, stdout) = _case.RunAt("before-clean-delete", ["clean", "topic"], () => _case.WhenGitRuns("*' ls-remote -- origin '*",
            made == "a file in the clone" ? $"echo mine > '{important}'" : $"\"$real\" clone -q '{_case.Origin}' '{Path.GetDirectoryName(important)}'; echo mine > '{important}'"));

        Assert.True(code == 2, stdout);
        Assert.StartsWith($"failed {tree}: it changed while it was being archived", LineFor(stdout, tree));
        Assert.Equal("mine\n", File.ReadAllText(important));
        Assert.True(_case.HasBranch("topic"));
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
        _case.WhenGitRuns("*' worktree remove '*", $"\"$real\" worktree lock --reason editing '{tree}'");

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

    [SkippableTheory]
    [InlineData("git removed the worktree", 0)]
    [InlineData("somebody else removed the worktree", 2)]
    [InlineData("git could not finish", 2)]
    [Trait("Job", "trap: DYD-4847, DYD-4862 once git had dropped the registration, archive clean deleted whatever folder was at the path, a new one too")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AFolderMadeAtThePathMeanwhile_IsKept(string after, int expected)
    {
        Skip.If(OperatingSystem.IsWindows() || Environment.UserName == "root", "The git that stands in is a Unix shell script, and a read-only folder does not stop root.");
        var trees = _case.Machine.Folder("trees");
        var tree = _case.AddWorktree("topic", Path.Combine(trees, "topic"));
        var anew = $"mkdir '{tree}'; echo mine > '{tree}/new.txt'";
        _case.WhenGitRuns("*' worktree remove '*", after switch
        {
            "git removed the worktree" => $"\"$real\" \"$@\"; {anew}; exit 0",
            "somebody else removed the worktree" => $"\"$real\" \"$@\"; {anew}",
            _ => $"chmod 555 '{trees}'; \"$real\" \"$@\"; code=$?; chmod 755 '{trees}'; mv '{tree}' '{trees}/rest'; {anew}; exit $code",
        });

        var (code, stdout, stderr) = _case.Clean("topic");

        Assert.True(code == expected, $"exit {code}, expected {expected}\n{stdout}{stderr}");
        Assert.Equal("mine\n", File.ReadAllText(Path.Combine(tree, "new.txt")));
        Assert.Equal(expected != 0, _case.HasBranch("topic"));
    }

    // The folder that holds the worktree is read-only, so git empties the worktree but cannot take its folder away.
    [SkippableFact]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a removal that git began and could not finish is failed, says so, and keeps the branch")]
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

    // Right before the branch is deleted, by whichever git command does that.
    [SkippableTheory]
    [InlineData("checked out in another worktree", "another worktree has it checked out")]
    [InlineData("moved to a commit origin lacks", "it moved after it was judged")]
    [Trait("Job", "trap: DYD-4867, DYD-4868 archive clean deleted a branch git had just refused to delete because another worktree had it checked out, which left that one with a zero HEAD, and one that no longer pointed at the commit judged on origin")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void ABranchThatIsTakenUpMeanwhile_IsKept(string change, string reason)
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that stands in is a Unix shell script.");
        var tree = _case.AddWorktree("topic");
        var other = Path.Combine(_case.Root, "other");
        var elsewhere = change.StartsWith("checked", StringComparison.Ordinal);
        if (!elsewhere)
            CommitFile(_case.Main, "local.txt", "not pushed\n");
        _case.WhenGitRuns("*' branch -d topic '*|*' update-ref '*' refs/heads/topic '*", elsewhere ? $"\"$real\" worktree add -q '{other}' topic" : "\"$real\" branch -f topic master");

        var (code, stdout, stderr) = _case.Clean("topic");

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(tree));
        Assert.Contains($"branch topic kept ({reason}", LineFor(stdout, tree));
        Assert.Equal(_case.Tip("master"), _case.Tip("refs/heads/topic"));
        if (elsewhere)
            Assert.Equal(_case.Tip("master"), Git(other, "rev-parse", "HEAD").Text.Trim());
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
            case "a folder whose .git links to the worktree's":
                Write(path, "notes.txt", "mine\n");
                File.CreateSymbolicLink(Path.Combine(path, ".git"), Path.Combine(moved, ".git"));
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
}
