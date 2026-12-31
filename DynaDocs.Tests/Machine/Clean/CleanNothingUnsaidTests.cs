namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanNothingUnsaidTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("an ignored file in a folder named bin, obj, node_modules or .vs went without a copy or its name, also where the folder is tracked source; only a folder git ignores as such, with nothing tracked in it, is build output, and the worktree's line names it")]
    [InlineData("bin/secret.local", "copied")]
    [InlineData("obj/build.dll", "copied")]
    [InlineData("tools/bin/only.local", "copied")]
    [InlineData("dydo/agents/a/bin/secret.local", "copied")]
    [InlineData("dydo/agents/a/.vs/only.local", "copied")]
    [InlineData("dydo/agents/a/obj/beside-tracked.dll", "copied")]
    [InlineData("bin/Debug/app.dll", "named")]
    [InlineData("cache/data", "named")]
    [InlineData("out/bin/app.dll", "build output")]
    [InlineData("node_modules/p/index.js", "build output")]
    [Trait("Job", "trap: DYD-4424 an ignored file in a folder named bin, obj, node_modules or .vs went without a copy or its name, also where the folder is tracked source; only a folder git ignores as such, with nothing tracked in it, is build output, and the worktree's line names it")]
    public void AnIgnoredFile_IsCopiedOrNamed(string file, string outcome)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", "*.local\ncache/\nout/bin/\nnode_modules/\nobj/\nbin/Debug/\n");
        foreach (var tracked in new[] { "bin/run.sh", "obj/kept.txt", "dydo/agents/a/bin/run.sh", "dydo/agents/a/obj/kept.txt" })
            Write(tree, tracked, "tracked\n");
        Git(tree, "add", "--force", ".");
        Git(tree, "commit", "-q", "-m", "tracked source");
        Write(tree, file, "only here\n");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.True(dry.Code == 0 && real.Code == 0, dry.Stdout + real.Stdout);
        var folder = file[..(file.LastIndexOf('/') + 1)];
        Assert.All(new[] { dry, real }, run =>
        {
            Assert.Equal(outcome == "named", run.Stderr.Contains($"NOT KEPT   {folder}\n", StringComparison.Ordinal));
            Assert.Equal(outcome == "build output", LineFor(run.Stdout, tree).Contains("; build output not archived: ", StringComparison.Ordinal));
        });
        if (outcome != "copied")
            return;
        DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(tree, file)));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("what git does not list, or an entry cannot hold, went with the worktree without a word")]
    [InlineData("files in a folder named .git that is no repository", "it contains notes/.git, which is no repository")]
    [InlineData("a merge of notes that is not finished", "a Git operation is under way there (NOTES_MERGE_REF)")]
    [InlineData("a private ref that names no commit", "its private ref refs/worktree/mine names a blob")]
    [Trait("Job", "trap: DYD-4376 what git does not list, or an entry cannot hold, went with the worktree without a word")]
    public void WhatCanBeNeitherCopiedNorNamed_KeepsTheWorktree(string state, string reason)
    {
        var tree = _case.AddWorktree("feature");
        switch (state)
        {
            case "files in a folder named .git that is no repository":
                Write(tree, "notes/.git/draft.md", "only here\n");
                break;
            case "a merge of notes that is not finished":
                Git(tree, "notes", "add", "-m", "ours", "HEAD");
                Git(tree, "notes", "--ref=theirs", "add", "-m", "theirs", "HEAD");
                Assert.False(DynaDocs.Services.GitRunner.Run(tree, "notes", "merge", "theirs").Ok, "the notes merged");
                break;
            default:
                Git(tree, "update-ref", "refs/worktree/mine", Git(tree, "hash-object", "-w", "readme.md").Text.Trim());
                break;
        }

        var (code, stdout, _) = _case.Clean(tree);

        Assert.Equal(2, code);
        Assert.Contains(reason, LineFor(stdout, tree));
        Assert.True(Directory.Exists(tree));
        Assert.Empty(_case.ArchiveEntries());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md What is archived, a copied file comes back with its mode")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md What is archived, a copied file comes back with its mode")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AnExecutableFile_ComesBackExecutable()
    {
        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        var tree = _case.AddWorktree("feature");
        Write(tree, "run.sh", "#!/bin/sh\n");
        File.SetUnixFileMode(Path.Combine(tree, "run.sh"), mode);

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));
        Assert.Equal(mode, File.GetUnixFileMode(Path.Combine(tree, "run.sh")));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a commit that only the log of a submodule or clone names, such as an amended one, went with the worktree without a word")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-4376 a commit that only the log of a submodule or clone names, such as an amended one, went with the worktree without a word")]
    public void ACommitOnlyAnInnerLogNames_IsNamed(bool deinitialized)
    {
        var tree = _case.AddWorktree("feature");
        var submodule = _case.AddSubmodule(tree);
        CommitFile(submodule, "dropped.txt", "dropped\n");
        var dropped = Git(submodule, "rev-parse", "HEAD").Text.Trim();
        Git(submodule, "reset", "-q", "--hard", "HEAD~1");
        if (deinitialized)
            Git(tree, "submodule", "-q", "deinit", "-f", "lib");

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.Contains($": commit {dropped}, which only its log names", stderr);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("without logs, ORIG_HEAD is the last thing that names the commit a reset left; it went with the worktree")]
    [Trait("Job", "trap: DYD-4376 without logs, ORIG_HEAD is the last thing that names the commit a reset left; it went with the worktree")]
    public void WhatOrigHeadNames_ComesBack()
    {
        Git(_case.Main, "config", "core.logAllRefUpdates", "false");
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "only.txt", "only here\n");
        var commit = Git(tree, "rev-parse", "HEAD").Text.Trim();
        Git(tree, "reset", "-q", "--hard", "HEAD~1");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Git(_case.Main, "gc", "-q", "--prune=now");
        var (restored, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));
        Assert.True(restored == 0, output);
        Assert.Equal(commit, Git(_case.Main, "for-each-ref", "--format=%(objectname)", "refs/dydo-restored").Text.Trim());
    }
}
