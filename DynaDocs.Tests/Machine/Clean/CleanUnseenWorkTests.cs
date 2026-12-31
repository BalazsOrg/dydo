namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanUnseenWorkTests : IDisposable
{
    private const string LfsId = "a0ed8d261744889f04abc380dce6136d41946b10be0d7e5b567f0c2cefcb9026";

    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("An ignored regular file with a build folder's name was discarded as build output")]
    [Trait("Job", "trap: DYD-4562 a file named obj went as build output even though it was ignored one file at a time")]
    public void AnIgnoredFileNamedObj_ComesBack()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", "obj\n");
        Write(tree, "obj", "only here\n");
        Write(tree, "notes", "notes\n");

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0 && stderr.Contains("ignored    obj", StringComparison.Ordinal), stdout + stderr);
        Restore();
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(tree, "obj")));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("An ignored folder replacing a tracked file hid work even in a clone inside it")]
    [Trait("Job", "trap: DYD-5198 an ignored folder that replaced a tracked file went without a word, including any clone inside it")]
    public void AnIgnoredFolderInPlaceOfAFile_IsCheckedAndNamed()
    {
        Write(_case.Main, "bin/tool", "tracked\n");
        Git(_case.Main, "add", "-f", "bin/tool");
        Commit(_case.Main, "track a tool");
        var tree = _case.AddWorktree("feature");
        File.Delete(Path.Combine(tree, "bin", "tool"));
        Write(tree, "bin/tool/main", "only here\n");
        var inside = Path.Combine(tree, "bin", "tool", "inside");
        Git(tree, "clone", "-q", _case.Origin, inside);
        Write(inside, "draft", "unsaved\n");

        var blocked = _case.Clean("--dry-run", tree);
        File.Delete(Path.Combine(inside, "draft"));
        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 0 && run.Stderr.Contains("NOT KEPT   bin/tool/", StringComparison.Ordinal), run.Stdout + run.Stderr));
        Assert.False(Directory.Exists(tree));
        Assert.True(blocked.Code == 2 && blocked.Stdout.Contains("bin/tool/inside/", StringComparison.Ordinal), blocked.Stdout);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bin/")]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("A folder name that could not be decoded hid an entire clone")]
    [Trait("Job", "trap: DYD-5199 a clone below a non-UTF-8 folder went with all its work because the decoded name opened no such folder")]
    public void AFolderWhoseNameCannotBeRead_KeepsTheWorktree(string prefix)
    {
        if (!OperatingSystem.IsLinux())
            return;
        var tree = _case.AddWorktree("feature");
        var inside = Path.Combine(tree, prefix, "cafe", "inside");
        Git(tree, "clone", "-q", _case.Origin, inside);
        Write(inside, "draft", "unsaved\n");
        var name = prefix + "caf$(printf '\\351')";
        Git(tree, "-c", $"alias.rename=!mv {prefix}cafe {name}", "rename");
        try
        {
            var dry = _case.Clean("--dry-run", tree);
            var real = _case.Clean(tree);

            Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 2 && run.Stdout.Contains("UTF-8", StringComparison.Ordinal), run.Stdout + run.Stderr));
        }
        finally
        {
            if (Directory.Exists(tree))
                Git(tree, "-c", $"alias.rename=!mv {name} {prefix}cafe", "rename");
        }
        Assert.Equal("unsaved\n", File.ReadAllText(Path.Combine(inside, "draft")));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("A clone's ignored files went without being named")]
    [Trait("Job", "trap: DYD-5200 the warning named only the clone, so its ignored files went without a word")]
    public void WhatACloneIgnores_IsNamedAsNotKept()
    {
        var tree = _case.AddWorktree("feature");
        var clone = Inner("clone", tree);
        Write(clone, ".git/info/exclude", "*.local\n");
        Write(clone, "config/private.local", "only here\n");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 0 && run.Stderr.Contains("NOT KEPT   clone/config/private.local", StringComparison.Ordinal), run.Stdout + run.Stderr));
        Assert.False(Directory.Exists(tree));
    }

    [Theory]
    [InlineData("clone")]
    [InlineData("submodule")]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("The pushed commit did not include the tag message")]
    [Trait("Job", "trap: DYD-5200 a pushed commit did not save the message of an unpushed annotated tag on it")]
    public void AnAnnotatedTag_KeepsTheTreeUntilTheTagItselfIsPushed(string kind)
    {
        var tree = _case.AddWorktree("feature");
        var inner = Inner(kind, tree);
        Git(inner, "tag", "-a", "v1", "-m", "release notes");

        var kept = _case.Clean(tree);

        Assert.True(kept.Code == 2 && kept.Stdout.Contains("tag v1", StringComparison.Ordinal), kept.Stdout + kept.Stderr);
        Assert.Contains("release notes", Git(inner, "tag", "-l", "-n", "v1").Text);
        Git(inner, "push", "-q", "origin", "v1");
        var removed = _case.Clean(tree);
        Assert.True(removed.Code == 0 && !Directory.Exists(tree), removed.Stdout + removed.Stderr);
    }

    [Theory]
    [InlineData("clone")]
    [InlineData("submodule")]
    [InlineData("submodule, not checked out")]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("Pushing a Git LFS pointer did not prove the file was uploaded")]
    [Trait("Job", "trap: DYD-5244 pushing a Git LFS pointer without its object lost the only copy when the inner repository went")]
    public void ALocalLfsObject_KeepsTheWorktreeEvenWhenThePointerWasPushed(string kind)
    {
        var tree = _case.AddWorktree("feature");
        var inner = Inner(kind, tree);
        var store = Git(inner, "rev-parse", "--absolute-git-dir").Text.Trim();
        var path = Path.Combine("lfs", "objects", "a0", "ed", LfsId);
        Write(store, path, "ONLY COPY\n");
        CommitFile(inner, "large.bin", $"version https://git-lfs.github.com/spec/v1\noid sha256:{LfsId}\nsize 10\n");
        Push(inner);
        if (kind.EndsWith("not checked out", StringComparison.Ordinal))
            Git(tree, "submodule", "-q", "deinit", "-f", "lib");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 2 && run.Stdout.Contains("Git LFS", StringComparison.Ordinal), run.Stdout + run.Stderr));
        Assert.Equal("ONLY COPY\n", File.ReadAllText(Path.Combine(store, path)));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("A clone could hold the last checked-out copy of a Git LFS file")]
    [Trait("Job", "trap: DYD-5244 a matching Git LFS pointer did not prove another copy existed after the local object went")]
    public void ACheckedOutLfsFile_StaysUntilItsBytesAreSafeOutsideTheClone()
    {
        var tree = _case.AddWorktree("feature");
        var inner = Inner("clone", tree);
        var store = Path.Combine(_case.Root, "shared objects");
        Git(inner, "config", "lfs.storage", store);
        Git(inner, "config", "filter.lfs.clean", $"cat >/dev/null; printf 'version https://git-lfs.github.com/spec/v1\\noid sha256:{LfsId}\\nsize 10\\n'");
        Write(inner, ".gitattributes", "large.bin filter=lfs -text\n");
        CommitFile(inner, "large.bin", "ONLY COPY\n");
        Push(inner);

        var kept = _case.Clean(tree);

        Assert.True(kept.Code == 2 && kept.Stdout.Contains("large.bin", StringComparison.Ordinal), kept.Stdout + kept.Stderr);
        Write(store, $"objects/a0/ed/{LfsId}", File.ReadAllText(Path.Combine(inner, "large.bin")));
        var removed = _case.Clean(tree);
        Assert.True(removed.Code == 0 && !Directory.Exists(tree), removed.Stdout + removed.Stderr);
    }

    [Theory]
    [InlineData("a folder left out", "--cone")]
    [InlineData("a folder left out, sparse index", "--cone --sparse-index")]
    [InlineData("a pattern", "--no-cone")]
    [InlineData("narrowed over the edit", "--cone")]
    [Trait("Job", "trap: DYD-5195 an edited tracked file outside the sparse checkout went with the worktree without a word; it is named and archived, and comes back")]
    public void AnEditOutsideTheSparseCheckout_ComesBack(string how, string mode)
    {
        Write(_case.Main, "src/code.txt", "code\n");
        Write(_case.Main, "docs/guide.txt", "guide\n");
        Write(_case.Main, "docs/other.txt", "other\n");
        Commit(_case.Main, "two folders");
        var tree = _case.AddWorktree("feature");
        if (how.StartsWith("narrowed", StringComparison.Ordinal))
            Write(tree, "docs/guide.txt", "only here\n");
        Git(tree, ["sparse-checkout", "set", .. mode.Split(' '), "src"]);
        Write(tree, "docs/guide.txt", "only here\n");
        Assert.False(File.Exists(Path.Combine(tree, "docs", "other.txt")), "the sparse checkout left nothing out");

        var dry = _case.Clean("--dry-run", "feature");
        var real = _case.Clean("feature");

        Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 0 && run.Stderr.Contains("tracked    docs/guide.txt", StringComparison.Ordinal), $"exit {run.Code}\n{run.Stdout}{run.Stderr}"));
        Assert.DoesNotContain("other.txt", real.Stderr);
        Restore();
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(tree, "docs", "guide.txt")));
        Assert.Equal("other\n", File.ReadAllText(Path.Combine(tree, "docs", "other.txt")));
    }

    [Theory]
    [InlineData("the output changed")]
    [InlineData("the output changed, the length did not")]
    [InlineData("the rest is committed")]
    [Trait("Job", "trap: DYD-5196 what a clean filter leaves out of a file, such as the outputs of a notebook, went without a word when Git saw no other change in it; the file is archived with its own bytes and comes back with them")]
    public void WhatAFilterLeavesOut_ComesBack(string state)
    {
        SetUpFilter(_case.Main);
        Write(_case.Main, "run.nb", "code\n");
        Commit(_case.Main, "a notebook");
        var tree = _case.AddWorktree("feature");
        var content = (state == "the rest is committed" ? "more code\n" : "code\n") + "OUT only here\r\n";
        if (state == "the output changed, the length did not")
        {
            Write(tree, "run.nb", "code\nOUT only once\r\n");
            Git(tree, "add", "run.nb");
        }
        Write(tree, "run.nb", content);
        if (state == "the rest is committed")
            Commit(tree, "more code");

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains("tracked    run.nb", stderr);
        Restore();
        Assert.Equal(content, File.ReadAllText(Path.Combine(tree, "run.nb")));
    }

    [Theory]
    [InlineData("line endings")]
    [InlineData("line endings, by the user's setting")]
    [InlineData("the commit Git wrote into $Id$ before the last one")]
    [InlineData("a filter that puts back what it changed")]
    [InlineData("Git LFS, which is not installed")]
    [Trait("Job", "trap: DYD-5196 a check that compares the files with what Git stores would archive every file with other line endings, with Git's own $Id$, or behind git-crypt or Git LFS, with every worktree")]
    public void WhatGitOnlyConverts_IsNotWork(string conversion)
    {
        var (text, there) = ("one\ntwo\n", "one\ntwo\n");
        if (conversion.StartsWith("line endings", StringComparison.Ordinal))
            there = "one\r\ntwo\n";
        switch (conversion)
        {
            case "the commit Git wrote into $Id$ before the last one":
                Write(_case.Main, ".gitattributes", "*.txt ident\n");
                (text, there) = ("$Id$\n", "$Id: 5626abf0f72e58d7a153368ba57db4c673c0e171 $\n");
                break;
            case "line endings":
                Write(_case.Main, ".gitattributes", "*.txt text eol=crlf\n");
                break;
            case "line endings, by the user's setting":
                Git(_case.Main, "config", "core.autocrlf", "true");
                break;
            case "a filter that puts back what it changed":
                Write(_case.Main, ".gitattributes", "*.txt filter=turn\n");
                Git(_case.Main, "config", "filter.turn.clean", "tr a-z b-za");
                Git(_case.Main, "config", "filter.turn.smudge", "tr b-za a-z");
                break;
            default:
                Write(_case.Main, ".gitattributes", "*.txt filter=lfs\n");
                Git(_case.Main, "config", "filter.lfs.clean", $"cat >/dev/null; printf 'version https://git-lfs.github.com/spec/v1\\noid sha256:{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("one\ntwo\n"u8)).ToLowerInvariant()}\\nsize 8\\n'");
                Git(_case.Main, "config", "filter.lfs.smudge", $"cat; touch '{_case.Root}/downloaded'");
                break;
        }
        Write(_case.Main, "file.txt", text);
        Commit(_case.Main, "a file Git converts");
        var tree = _case.AddWorktree("feature");
        File.Delete(Path.Combine(_case.Root, "downloaded"));
        Write(tree, "file.txt", there);

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.Equal("", stderr);
        Assert.StartsWith($"removed {tree}; ", LineFor(stdout, tree));
        Assert.Empty(_case.ArchiveEntries());
        Assert.False(File.Exists(Path.Combine(_case.Root, "downloaded")), "Git LFS was asked for the file");
    }

    [Theory]
    [InlineData("submodule", "a rebase that put changes aside", "submodule lib is in the middle of a Git operation (rebase-merge) that can hold changes; finish or abort it first")]
    [InlineData("submodule, not checked out", "a rebase that put changes aside", "is in the middle of a Git operation (rebase-merge) that can hold changes; finish or abort it first")]
    [InlineData("clone", "a rebase that put changes aside", "it contains another Git repository, clone/, which is in the middle of a Git operation (rebase-merge) that can hold changes; finish or abort it first")]
    [InlineData("clone", "patches that git am stopped at", "it contains another Git repository, clone/, which is in the middle of a Git operation (rebase-apply) that can hold changes; finish or abort it first")]
    [InlineData("submodule", "what a filter leaves out", "submodule lib has a part of run.nb that is not committed, since a Git filter leaves it out; copy that file out, then delete it and check it out again, first")]
    [InlineData("clone", "what a filter leaves out", "it contains another Git repository, clone/, which has a part of run.nb that is not committed, since a Git filter leaves it out; copy that file out, then delete it and check it out again, first")]
    [InlineData("worktree of another repository", "a lock", "it contains another Git repository, clone/, which is a locked worktree of another repository; unlock it there first")]
    [Trait("Job", "trap: DYD-5197, DYD-5196, DYD-5201 a submodule or clone went with the worktree although a paused rebase or git am held changes in it, a filter had left a part of a file out, or it was a locked worktree")]
    public void ARepositoryInside_KeepsTheWorktree_ForWhatGitStatusLeavesOut(string kind, string work, string reason)
    {
        var tree = _case.AddWorktree("feature");
        var inner = Inner(kind, tree);
        Arrange(work, inner);
        if (kind.EndsWith("not checked out", StringComparison.Ordinal))
            Git(tree, "submodule", "-q", "deinit", "-f", "lib");
        else
            Assert.Equal("", Git(inner, "status", "--porcelain").Text);

        foreach (var args in new[] { new[] { "--dry-run", tree }, [tree] })
        {
            var (code, stdout, _) = _case.Clean(args);

            Assert.True(code == 2, stdout);
            Assert.StartsWith($"skipped {tree}: ", LineFor(stdout, tree));
            Assert.Contains(reason, LineFor(stdout, tree));
        }
        Assert.True(Directory.Exists(tree));
    }

    [Theory]
    [InlineData("the worktree itself")]
    [InlineData("submodule")]
    [InlineData("submodule, not checked out")]
    [InlineData("clone")]
    [Trait("Job", "trap: DYD-5242 a finished rebase kept the worktree for good, since Git leaves REBASE_HEAD behind")]
    public void ARebase_KeepsTheWorktree_OnlyUntilItIsFinished(string kind)
    {
        var tree = _case.AddWorktree("feature");
        var inner = kind == "the worktree itself" ? tree : Inner(kind, tree);
        var file = FirstFile(inner);
        CommitFile(inner, file, "theirs\n");
        Git(inner, "tag", "theirs");
        Git(inner, "reset", "-q", "--hard", "HEAD~1");
        CommitFile(inner, file, "mine\n");
        Assert.False(DynaDocs.Services.GitRunner.Run(inner, "rebase", "-q", "theirs").Ok, "the rebase did not stop");

        var (stopped, said, _) = _case.Clean("--dry-run", tree);

        Assert.True(stopped == 2, said);
        Assert.Contains("a Git operation", LineFor(said, tree));

        Write(inner, file, "both\n");
        Git(inner, "add", file);
        Git(inner, "-c", "core.editor=true", "rebase", "--continue");
        Push(inner);
        if (kind.StartsWith("submodule", StringComparison.Ordinal))
            Commit(tree, "the new lib");
        if (kind.EndsWith("not checked out", StringComparison.Ordinal))
            Git(tree, "submodule", "-q", "deinit", "-f", "lib");

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout + stderr);
        Assert.StartsWith($"removed {tree}; ", LineFor(stdout, tree));
        Assert.False(Directory.Exists(tree));
    }

    private string Inner(string kind, string tree)
    {
        var path = Path.Combine(tree, "clone");
        if (kind.StartsWith("submodule", StringComparison.Ordinal))
            return _case.AddSubmodule(tree);
        Git(_case.Root, "clone", "-q", _case.Origin, kind == "clone" ? path : Path.Combine(_case.Root, "second"));
        if (kind != "clone")
            Git(Path.Combine(_case.Root, "second"), "worktree", "add", "-q", "--detach", path);
        Git(path, "config", "user.name", "Test");
        Git(path, "config", "user.email", "test@example.com");
        return path;
    }

    private void Arrange(string work, string inner)
    {
        var file = FirstFile(inner);
        switch (work)
        {
            case "a lock":
                Git(Path.Combine(_case.Root, "second"), "worktree", "lock", inner);
                break;
            case "what a filter leaves out":
                SetUpFilter(inner);
                Write(inner, "run.nb", "code\nOUT only here\n");
                Commit(inner, "a notebook");
                Push(inner);
                break;
            case "a rebase that put changes aside":
                CommitFile(inner, "next.txt", "next\n");
                Push(inner);
                Write(inner, file, "only here\n");
                Git(inner, "-c", "sequence.editor=sed -i.bak 1s/^pick/edit/", "rebase", "-q", "-i", "--autostash", "HEAD~1");
                Assert.True(File.Exists(Path.Combine(Git(inner, "rev-parse", "--absolute-git-dir").Text.Trim(), "rebase-merge", "autostash")), "the rebase put nothing aside");
                break;
            default:
                CommitFile(inner, file, "somebody else's\n");
                var patch = Git(inner, "format-patch", "-1", "--stdout").Text;
                Git(inner, "reset", "-q", "--hard", "HEAD~1");
                CommitFile(inner, file, "mine\n");
                Push(inner);
                File.WriteAllText(Path.Combine(_case.Root, "mail"), patch);
                Assert.False(DynaDocs.Services.GitRunner.Run(inner, "am", "-q", Path.Combine(_case.Root, "mail")).Ok);
                break;
        }
    }

    private static string FirstFile(string repository) => File.Exists(Path.Combine(repository, "lib.txt")) ? "lib.txt" : "readme.md";

    private static void Push(string inner)
    {
        Git(inner, "push", "-q", "origin", "HEAD:refs/heads/next");
        Git(inner, "fetch", "-q", "origin");
    }

    private static void SetUpFilter(string repository)
    {
        Git(repository, "config", "filter.strip.clean", "sed /^OUT/d");
        Write(repository, ".gitattributes", "*.nb filter=strip\n");
    }

    private void Restore()
    {
        var (code, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));
        Assert.True(code == 0, output);
    }
}
