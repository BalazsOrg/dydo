namespace DynaDocs.Tests.Machine.Clean;

using DynaDocs.Services;
using static CleanCase;

/// <summary>
/// What <c>dydo clean</c> does with a removed worktree's local branch: deleted when origin's default
/// branch holds everything on it, kept with the reason otherwise (dydo-commands-worktrees.md, Branches).
/// </summary>
[Collection("Integration")]
public sealed class CleanBranchTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [InlineData("merged on origin, the main checkout stale", "")]
    [InlineData("merged on origin and in the main checkout", "")]
    [InlineData("squash merged, origin moved on", "")]
    [InlineData("rebase merged", "")]
    [InlineData("squash merged past an undefined merge driver", "")]
    [InlineData("squash merged", "odd; pa:th with space")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo clean, a branch whose tip origin's default reaches, or which leaves no changes to merge (squash or rebase), is deleted, through git branch -d or the verified update-ref; trap: an object store path holding a separator broke the squash check")]
    public void ABranchOriginHolds_IsDeleted(string landing, string folder)
    {
        var reason = landing.StartsWith("merged", StringComparison.Ordinal) ? "merged into" : "no changes left to merge into";
        if (OperatingSystem.IsWindows())
            folder = folder.Replace(":", "", StringComparison.Ordinal); // a colon is no Windows path character
        var main = folder.Length == 0 ? _case.Main : Clone(folder);
        var tree = AddTree(main, "feature");
        CommitFile(tree, "one.txt", "first\n");
        CommitFile(tree, "two.txt", "second\n");
        switch (landing)
        {
            case "merged on origin, the main checkout stale":
                Git(tree, "push", "-q", "origin", "feature:master");
                break;
            case "merged on origin and in the main checkout":
                Git(tree, "push", "-q", "origin", "feature:master");
                Git(main, "merge", "-q", "--ff-only", "origin/master");
                break;
            case "rebase merged":
                var fork = Git(main, "merge-base", "master", "feature").Text.Trim();
                CommitFile(main, "other.txt", "master moved on\n");
                Git(main, "cherry-pick", $"{fork}..feature");
                Git(main, "push", "-q", "origin", "master");
                break;
            case "squash merged past an undefined merge driver":
                Write(main, ".gitattributes", "one.txt merge=nowhere\n");
                Commit(main, "attributes");
                Squash(main, "feature");
                break;
            default:
                Squash(main, "feature");
                CommitFile(main, "later.txt", "landed after the squash\n");
                Git(main, "push", "-q", "origin", "master");
                break;
        }

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains($"; branch feature deleted ({reason} origin/master)", LineFor(stdout, tree));
        Assert.False(GitRunner.Run(main, "rev-parse", "--verify", "--quiet", "refs/heads/feature").Ok);
    }

    [SkippableFact]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo clean, the squash check runs in the repository's object format, SHA-256 included")]
    public void ASquashMergedBranch_InASha256Repository_IsDeleted()
    {
        Skip.IfNot(CanUseSha256(), "this git cannot create SHA-256 repositories");
        using var sha256 = new CleanCase("sha256");
        var tree = sha256.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        CommitFile(tree, "two.txt", "second\n");
        sha256.SquashIntoOriginMaster("feature");

        var (code, stdout, stderr) = sha256.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.False(sha256.HasBranch("feature"));
    }

    [Theory]
    [InlineData("pushed, not merged", "not merged into origin/master")]
    [InlineData("no origin", "no origin remote")]
    [InlineData("fetch fails", "git fetch --prune origin failed")]
    [InlineData("origin has no default", "origin has no default branch")]
    [InlineData("unpushed commits", "not merged into origin/master")]
    [InlineData("squash merged, then a commit", "not merged into origin/master")]
    [InlineData("squash merged, then reverted", "not merged into origin/master")]
    [InlineData("merged only into a stale origin/HEAD", "not merged into origin/main")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo clean, otherwise the branch is kept and the line says why (not merged, no origin, fetch failed), judged against the default origin advertises now; trap: DYD-363 unpushed work, work after a squash and a reverted squash were deleted")]
    public void ABranchOriginLacks_IsKeptAtItsTip_WithTheReason(string state, string reason)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        switch (state)
        {
            case "pushed, not merged":
                Git(tree, "push", "-q", "-u", "origin", "feature");
                break;
            case "no origin":
                Git(_case.Main, "remote", "remove", "origin");
                break;
            case "fetch fails":
                Git(_case.Main, "remote", "set-url", "origin", Path.Combine(_case.Root, "gone.git"));
                break;
            case "origin has no default":
                Git(_case.Main, "remote", "set-head", "origin", "--delete");
                Git(_case.Main, "config", "remote.origin.followRemoteHEAD", "never");
                Git(_case.Main, "push", "-q", "origin", "master:trunk");
                Git(_case.Origin, "symbolic-ref", "HEAD", "refs/heads/nothing");
                Git(_case.Main, "push", "-q", "origin", ":master");
                break;
            case "squash merged, then a commit":
                _case.SquashIntoOriginMaster("feature");
                CommitFile(tree, "after.txt", "not on origin\n");
                break;
            case "squash merged, then reverted":
                _case.SquashIntoOriginMaster("feature");
                Git(_case.Main, "revert", "--no-edit", "HEAD");
                Git(_case.Main, "push", "-q", "origin", "master");
                break;
            case "merged only into a stale origin/HEAD":
                Git(_case.Main, "config", "remote.origin.followRemoteHEAD", "never");
                Git(_case.Main, "push", "-q", "origin", "master:main");
                Git(tree, "push", "-q", "origin", "feature:master");
                Git(_case.Origin, "symbolic-ref", "HEAD", "refs/heads/main");
                break;
        }
        var tip = _case.Tip("refs/heads/feature");

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(0, code);
        Assert.False(Directory.Exists(tree));
        Assert.Contains($"; branch feature kept ({reason}", LineFor(stdout, tree));
        Assert.Equal(tip, _case.Tip("refs/heads/feature"));
        if (state == "pushed, not merged")
            Assert.Contains("refs/heads/feature", Git(_case.Main, "ls-remote", "origin").Text);
        if (state == "merged only into a stale origin/HEAD")
            Assert.Equal("origin/master", Git(_case.Main, "symbolic-ref", "--short", "refs/remotes/origin/HEAD").Text.Trim());
    }

    // origin cannot answer, so the dry run judges by the stand-ins in order: the local origin/HEAD,
    // then origin/main, then origin/master. origin/main lacks the branch; origin/master holds it.
    [Theory]
    [InlineData("origin/HEAD names origin/master over origin/main", "would be deleted")]
    [InlineData("no origin/HEAD, origin/main and origin/master", "would be kept")]
    [InlineData("no origin/HEAD, origin/master only", "would be deleted")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo clean, only when origin cannot answer do the local origin/HEAD, then origin/main or origin/master, stand in")]
    public void WhenOriginCannotAnswer_TheLocalStandInsDecideInOrder(string refs, string verdict)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        if (refs.Contains("origin/main", StringComparison.Ordinal))
            Git(_case.Main, "push", "-q", "origin", "master:main");
        Git(tree, "push", "-q", "origin", "feature:master");
        if (refs.StartsWith("no origin/HEAD", StringComparison.Ordinal))
            Git(_case.Main, "remote", "set-head", "origin", "--delete");
        Git(_case.Main, "remote", "set-url", "origin", Path.Combine(_case.Root, "gone.git"));

        var (code, stdout, _) = _case.Clean("--dry-run", "feature");

        Assert.Equal(0, code);
        Assert.Contains($"; branch feature {verdict} (", LineFor(stdout, tree));
    }

    // Each source sets a "keep mine" driver that would resolve the branch's edit away and make the
    // merge look empty. The scratch merge reads none of them.
    [Theory]
    [InlineData("repository config, committed attributes", false)]
    [InlineData("repository config, info attributes", false)]
    [InlineData("GIT_CONFIG_COUNT", false)]
    [InlineData("GIT_CONFIG_COUNT", true)]
    [InlineData("GIT_CONFIG_PARAMETERS", false)]
    [InlineData("GIT_CONFIG_PARAMETERS", true)]
    [InlineData("GIT_CONFIG_SYSTEM", false)]
    [InlineData("global config", false)]
    [Trait("Job", "trap: DYD-363 a keep-mine merge driver, from the repository, the environment, the system or the global config, made an unmerged change look merged")]
    public void AKeepMineMergeDriver_DoesNotHideAnUnmergedChange(string source, bool dryRun)
    {
        Write(_case.Main, "F", "1\n2\n3\n4\n5\n6\n7\n8\n");
        if (source.EndsWith("committed attributes", StringComparison.Ordinal))
            Write(_case.Main, ".gitattributes", "F merge=keep\n");
        Commit(_case.Main, "eight lines");
        Git(_case.Main, "push", "-q", "origin", "master");
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "F", "one\n2\n3\n4\n5\n6\n7\n8\n");
        CommitFile(_case.Main, "F", "1\n2\n3\n4\n5\n6\n7\neight\n");
        Git(_case.Main, "push", "-q", "origin", "master");
        const string keep = "[merge]\n\tdefault = keep\n[merge \"keep\"]\n\tdriver = true\n";
        switch (source)
        {
            case "repository config, committed attributes":
                Git(_case.Main, "config", "merge.keep.driver", "true");
                break;
            case "repository config, info attributes":
                Write(_case.Main, Path.Combine(".git", "info", "attributes"), "F merge=keep\n");
                Git(_case.Main, "config", "merge.keep.driver", "true");
                break;
            case "GIT_CONFIG_COUNT":
                _case.Machine.Set("GIT_CONFIG_COUNT", "2");
                _case.Machine.Set("GIT_CONFIG_KEY_0", "merge.default");
                _case.Machine.Set("GIT_CONFIG_VALUE_0", "keep");
                _case.Machine.Set("GIT_CONFIG_KEY_1", "merge.keep.driver");
                _case.Machine.Set("GIT_CONFIG_VALUE_1", "true");
                break;
            case "GIT_CONFIG_PARAMETERS":
                _case.Machine.Set("GIT_CONFIG_PARAMETERS", "'merge.default'='keep' 'merge.keep.driver'='true'");
                break;
            case "GIT_CONFIG_SYSTEM":
                var system = Path.Combine(_case.Machine.Scratch, "system-gitconfig");
                File.WriteAllText(system, keep);
                _case.Machine.Set("GIT_CONFIG_NOSYSTEM", null);
                _case.Machine.Set("GIT_CONFIG_SYSTEM", system);
                break;
            default:
                File.WriteAllText(_case.Machine.GlobalConfig, keep);
                break;
        }

        var (code, stdout, _) = dryRun ? _case.Clean("--dry-run", "feature") : _case.Clean("feature");

        Assert.Equal(0, code);
        Assert.Contains("; branch feature " + (dryRun ? "would be kept" : "kept") + " (not merged", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("feature"));
    }

    // A hook moves the branch while clean fetches, after clean read the tip it judges.
    [Fact]
    [Trait("Job", "trap: DYD-363 a branch that moved after the verdict was deleted; the update-ref deletes only the verified tip")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void ABranchThatMovesAfterItsVerdict_IsKeptAtItsNewTip()
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "feature.txt", "done\n");
        Git(tree, "push", "-q", "origin", "feature:master");
        var verified = _case.Tip("feature");
        var moved = Git(_case.Main, "commit-tree", "-p", verified, "-m", "late", $"{verified}^{{tree}}").Text.Trim();
        Git(_case.Origin, "branch", "extra", "master");
        var marker = Path.Combine(_case.Machine.Scratch, "moved");
        var hook = Path.Combine(_case.Hooks, "reference-transaction");
        File.WriteAllText(hook, $"#!/bin/sh\n[ \"$1\" = committed ] || exit 0\n[ -e '{marker}' ] && exit 0\n"
            + $"grep -q refs/remotes/origin/extra || exit 0\ntouch '{marker}'\ngit update-ref refs/heads/feature {moved}\n");
        File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var (code, stdout, _) = _case.Clean("feature");

        Assert.True(File.Exists(marker), "the hook never ran, so the branch never moved");
        Assert.Equal(0, code);
        Assert.Contains("; branch feature kept (", LineFor(stdout, tree));
        Assert.Equal(moved, _case.Tip("refs/heads/feature"));
    }

    // One branch merges to origin's tree, the other to a new tree; origin also moved since the last fetch.
    [Fact]
    [Trait("Job", "trap: DYD-376 a dry run wrote objects; contract: dydo-commands-worktrees.md --dry-run fetches nothing and changes nothing")]
    public void ADryRun_WritesNoObject_MovesNoRef_AndFetchesNothing()
    {
        var squashed = _case.AddWorktree("squashed");
        var extended = _case.AddWorktree("extended");
        CommitFile(squashed, "one.txt", "first\n");
        _case.SquashIntoOriginMaster("squashed");
        CommitFile(extended, "one.txt", "first\n");
        CommitFile(extended, "two.txt", "only here\n");
        Git(_case.Origin, "branch", "elsewhere", "master");
        var objects = _case.AllObjects();
        var refs = Git(_case.Main, "for-each-ref").Text;

        var (code, stdout, _) = _case.Clean("--dry-run", "squashed", "extended");

        Assert.Equal(0, code);
        Assert.Contains("; branch squashed would be deleted (", LineFor(stdout, squashed));
        Assert.Contains("; branch extended would be kept (", LineFor(stdout, extended));
        Assert.Equal(objects, _case.AllObjects());
        Assert.Equal(refs, Git(_case.Main, "for-each-ref").Text);
    }

    private string Clone(string folder)
    {
        var main = Path.Combine(_case.Root, folder, "main");
        Directory.CreateDirectory(Path.GetDirectoryName(main)!);
        Git(_case.Root, "clone", "-q", _case.Origin, main);
        Git(main, "config", "user.name", "Test");
        Git(main, "config", "user.email", "test@example.com");
        Git(main, "config", "commit.gpgsign", "false");
        Git(main, "config", "core.hooksPath", _case.Hooks);
        Environment.CurrentDirectory = main;
        return main;
    }

    private static string AddTree(string main, string branch)
    {
        var tree = Path.Combine(main, ".claude", "worktrees", branch);
        Git(main, "worktree", "add", "-q", "-b", branch, tree);
        return tree;
    }

    private static void Squash(string main, string branch)
    {
        Git(main, "merge", "-q", "--squash", branch);
        Git(main, "commit", "-q", "-m", $"squash {branch}");
        Git(main, "push", "-q", "origin", "master");
    }
}
