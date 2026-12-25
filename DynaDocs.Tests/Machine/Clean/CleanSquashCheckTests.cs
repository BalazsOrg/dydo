namespace DynaDocs.Tests.Machine.Clean;

using static CleanCase;

/// <summary>
/// The squash check <c>dydo archive clean</c> runs when a branch's tip is not on origin's default: a merge in a
/// scratch bare repository that borrows the object store, in its object format, reading no config,
/// no inherited <c>GIT_*</c> and no attributes (dydo-commands-archive-clean.md, Branches).
/// </summary>
[Collection("Integration")]
public sealed class CleanSquashCheckTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [SkippableTheory]
    [InlineData(false, "deleted (no changes left to merge into origin/master)")]
    [InlineData(true, "kept (not merged into origin/master)")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, the squash check runs in the repository's object format, SHA-256 included; trap: DYD-363 a commit after the squash was deleted")]
    public void InASha256Repository_TheSquashCheckDecides(bool commitAfterTheSquash, string outcome)
    {
        Skip.IfNot(CanUseSha256(), "this git cannot create SHA-256 repositories");
        using var sha256 = new CleanCase("sha256");
        var tree = sha256.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        CommitFile(tree, "two.txt", "second\n");
        sha256.SquashIntoOriginMaster("feature");
        if (commitAfterTheSquash)
            CommitFile(tree, "after.txt", "not on origin\n");
        var tip = sha256.Tip("refs/heads/feature");

        var (code, stdout, stderr) = sha256.Clean("feature");

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains($"; branch feature {outcome}", LineFor(stdout, tree));
        Assert.Equal(commitAfterTheSquash, sha256.HasBranch("feature"));
        if (commitAfterTheSquash)
            Assert.Equal(tip, sha256.Tip("refs/heads/feature"));
    }

    [Theory]
    [InlineData("squash", "deleted (no changes left to merge into origin/master)")]
    [InlineData("rebase", "deleted (no changes left to merge into origin/master)")]
    [InlineData("squash, then a commit", "kept (not merged into origin/master)")]
    [Trait("Job", "trap: DYD-4670, in a shallow clone the squash check walked past the end of the history and kept every squash-merged branch; twin: work after the squash stays")]
    public void InAShallowClone_TheSquashCheckDecides(string landing, string outcome)
    {
        CommitFile(_case.Main, "older.txt", "older\n");
        Git(_case.Main, "push", "-q", "origin", "master");
        var shallow = Path.Combine(_case.Root, "shallow");
        Git(_case.Root, "clone", "-q", "--depth=1", "file://" + _case.Origin, shallow);
        foreach (var (key, value) in new[] { ("user.name", "Test"), ("user.email", "test@example.com"), ("commit.gpgsign", "false") })
            Git(shallow, "config", key, value);
        var tree = Path.Combine(_case.Root, "on-feature");
        Git(shallow, "worktree", "add", "-q", "-b", "feature", tree);
        CommitFile(tree, "one.txt", "first\n");
        CommitFile(tree, "two.txt", "second\n");
        Git(_case.Main, "fetch", "-q", tree, "feature:feature");
        CommitFile(_case.Main, "other.txt", "master moved on\n");
        if (landing == "rebase")
        {
            Git(_case.Main, "cherry-pick", "feature~1", "feature");
            Git(_case.Main, "push", "-q", "origin", "master");
        }
        else
        {
            _case.SquashIntoOriginMaster("feature");
        }
        if (landing.EndsWith("a commit", StringComparison.Ordinal))
            CommitFile(tree, "after.txt", "not on origin\n");
        Environment.CurrentDirectory = shallow;

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains($"; branch feature {outcome}", LineFor(stdout, tree));
    }

    // The branch takes back a change that origin still has. The commit that made it is their merge base, but the history is cut on
    // origin's way to it, so only an older one shows, and beside that the branch changed nothing.
    [Theory]
    [InlineData(false, "kept (not merged into origin/master)")]
    [InlineData(true, "kept (not merged into origin/master; the squash check failed: this shallow clone lacks history it needs, which git fetch --unshallow origin brings)")]
    [Trait("Job", "trap: DYD-4670, a merge base that is older than the real one, since a shallow clone hides that, makes a branch that takes a change back look merged")]
    public void ARevertInAShallowClone_IsNotTakenForMerged(bool cut, string outcome)
    {
        var main = _case.Main;
        Git(main, "branch", "old");
        CommitFile(main, "readme.md", "changed\n");
        var tree = _case.AddWorktree("feature");
        Git(tree, "revert", "--no-edit", "HEAD");
        CommitFile(main, "end.txt", "where the history ends\n");
        var end = _case.Tip("master");
        Git(main, "switch", "-q", "old");
        CommitFile(main, "side.txt", "side\n");
        Git(main, "switch", "-q", "master");
        Git(main, "merge", "-q", "--no-ff", "--no-edit", "old");
        Git(main, "push", "-q", "origin", "master");
        if (cut)
            File.WriteAllText(Path.Combine(main, ".git", "shallow"), end + "\n");

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains($"; branch feature {outcome}", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("feature"));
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

    // The builtin union driver needs no config: an XDG attributes file naming it would keep master's
    // changed line beside the branch's deletion of it, and the merge would equal origin's tree.
    [Fact]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, the squash check reads no attributes, so no builtin merge driver can resolve a change away; the user's XDG attributes included")]
    public void AUnionAttributeInTheUsersGitFolder_DoesNotHideADeletion()
    {
        Write(_case.Main, "F", "a\nb\nc\n");
        Commit(_case.Main, "three lines");
        Git(_case.Main, "push", "-q", "origin", "master");
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "F", "a\nc\n");
        CommitFile(_case.Main, "F", "a\nchanged\nc\n");
        Git(_case.Main, "push", "-q", "origin", "master");
        var xdg = _case.Machine.Folder("xdg");
        Write(xdg, Path.Combine("git", "attributes"), "F merge=union\n");
        _case.Machine.Set("XDG_CONFIG_HOME", xdg);

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(0, code);
        Assert.Contains("; branch feature kept (not merged into origin/master", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("feature"));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, when the squash check fails the branch is kept and the line says the squash check failed, even for a branch that would otherwise go")]
    public void ASquashCheckThatFails_KeepsTheBranch_AndSaysSo()
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "one.txt", "first\n");
        _case.SquashIntoOriginMaster("feature");
        var notAFolder = Path.Combine(_case.Machine.Scratch, "temp-is-a-file");
        File.WriteAllText(notAFolder, "not a folder");
        _case.Machine.Set(OperatingSystem.IsWindows() ? "TMP" : "TMPDIR", notAFolder);
        Assert.Equal(notAFolder, Path.TrimEndingDirectorySeparator(Path.GetTempPath()));

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(0, code);
        var line = LineFor(stdout, tree);
        Assert.Contains("; branch feature kept (not merged into origin/master; the squash check failed: ", line);
        Assert.Contains(notAFolder + Path.DirectorySeparatorChar, line);
        Assert.True(_case.HasBranch("feature"));
    }
}
