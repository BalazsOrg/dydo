namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanIdentityTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("archive clean deleted an independent clone at the path of a worktree that had been moved, with commits nothing else held; whatever took the place is skipped, by name, by --all, in a dry run and by the former dydo clean, and the registration and branch stay")]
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
        var line = named.Stdout.Split('\n')[0].TrimEnd();
        Assert.StartsWith($"skipped {tree}: ", line);
        Assert.Contains("git worktree repair", line);
        Assert.EndsWith("branch topic kept (worktree not removed)", line);
        Assert.All(new[] { dry, dryAll, branch, former, all }, run => Assert.Contains(line, run.Stdout));
        Assert.Equal(before, _case.State(tree));
        Assert.Empty(_case.ArchiveEntries());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, once git worktree repair names where the worktree is, as the skip advises, it is cleaned there and the folder at its old path stays")]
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

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("archive clean deleted a worktree's folder with a file nobody was told about, because git was set to read another folder or repository there; it is skipped, dry run included, and archive worktree refuses it too")]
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

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("archive clean, run where git had set its variables for another checkout, was told of that one's files and deleted an untracked file without archiving it")]
    [InlineData("GIT_DIR", ".git")]
    [InlineData("GIT_INDEX_FILE", ".git/index")]
    [InlineData("GIT_WORK_TREE", ".")]
    [Trait("Job", "trap: DYD-4873 archive clean, run where git had set its variables for another checkout, was told of that one's files and deleted an untracked file without archiving it")]
    public void WhatTheCallersGitVariablesName_IsNotAskedInstead(string variable, string of)
    {
        var tree = _case.AddWorktree("topic");
        CommitFile(_case.Main, "important.txt", "the main checkout's\n");
        Write(tree, "important.txt", "only here\n");
        _case.Machine.Set(variable, Path.GetFullPath(of, _case.Main));

        var (code, stdout, stderr) = _case.Clean("topic");

        Assert.True(code == 0, stdout + stderr);
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(Assert.Single(_case.ArchiveEntries()), "untracked", "important.txt")));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a check that compares paths as they are written refuses a worktree below a linked folder, which is still this repository's, and does not see the locked worktree inside it, which went too")]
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

    [Theory]
    [Feature("dydo.archive.clean"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("archive clean removed a worktree that was locked or moved while an earlier one was cleaned, or whatever stood at its path by then, and its branch or registration with it; it goes by what is true when it gets to a worktree, and only for the one that was there when it began")]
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
    [Feature("dydo.archive.clean"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("archive clean deleted a worktree although something had happened to it since its work was archived; one that was locked, replaced or given a repository inside meanwhile is skipped, and the line names the entry")]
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

    [SkippableTheory]
    [Feature("dydo.archive.clean"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("what somebody made in or beside a clone inside the worktree went when it was made while the clone's remote was being asked, since the clone had been looked at before that")]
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
