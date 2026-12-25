namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text.Json.Nodes;

/// <summary>
/// The targets <c>dydo archive</c> protects (dydo/reference/dydo-commands-worktrees.md, dydo
/// archive): the main, current, locked, missing and in-use worktrees, a branch checked out
/// elsewhere, the authoritative local default, and the T3 worktrees the production policy retains
/// (under <c>/.t3/worktrees/</c>, the settings' current and previous roots, or T3CODE_HOME), with
/// unreadable settings refusing too. Each refusal exits 2 and leaves every ref, registration and
/// file as it was, with nothing published.
/// </summary>
[Collection("Integration")]
public sealed class ArchiveProtectionTests : ArchiveCaseBase
{
    public static TheoryData<string> Protected =>
    [
        "main worktree", "current worktree", "locked worktree", "missing worktree", "busy worktree",
        "branch checked out elsewhere", "branch of the main worktree", "local default branch", "configured default branch",
        "worktree under a .t3/worktrees folder", "worktree under the T3 settings' root",
        "worktree under a previous T3 root", "worktree under T3CODE_HOME", "unreadable T3 settings",
    ];

    [SkippableTheory]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (protected targets and T3 worktrees are refused before anything changes)")]
    [MemberData(nameof(Protected))]
    public async Task ProtectedTarget_IsRefused_AndKeptWhole(string target)
    {
        var (from, args, tree) = Arrange(target);
        var files = tree != null && Directory.Exists(tree) ? TreeState.Of(tree) : null;
        var before = Targets();
        Process? busy = target == "busy worktree" ? Busy(tree!) : null;
        CommandResult result;
        try
        {
            result = await DydoInAsync(from, args);
        }
        finally
        {
            busy?.Kill(entireProcessTree: true);
            busy?.WaitForExit();
            busy?.Dispose();
        }

        Assert.True(result.ExitCode == 2, $"{target}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(before, Targets());
        if (files != null)
            Assert.Equal(files, TreeState.Of(tree!));
        Assert.Empty(ArchiveIds());
    }

    [SkippableTheory]
    [Trait("Job", "contract: DYD-1261 comment 10bae93d (a refused T3 worktree is named in one line: its path, its branch or detached HEAD, and why; by every subcommand that removes worktrees)")]
    [InlineData("worktree", "topic", "t3-1")]
    [InlineData("worktree", null, "t3-1")]
    [InlineData("worktree", "topic", "line\nbreak")]
    [InlineData("clean", "topic", "t3-1")]
    [InlineData("clean", null, "line\nbreak")]
    [InlineData("clean", "bidi\u202exyz\u2028z", "t3-1")]
    public async Task ARefusedT3Worktree_IsNamedInOneLine(string subcommand, string? branch, string folder)
    {
        var tree = Path.Combine(Host.Scratch, ".t3", "worktrees", folder);
        Git(["worktree", "add", "-q", .. branch == null ? new[] { "--detach" } : ["-b", branch], tree]);
        File.WriteAllText(Path.Combine(tree, "draft.txt"), "not committed\n");
        var before = Targets();

        var result = await DydoAsync("archive", subcommand, tree);

        result.AssertExitCode(2);
        Assert.DoesNotContain(result.Stdout, character => character is '\u202e' or '\u2028');
        branch = branch?.Replace("\u202e", "\\u202e", StringComparison.Ordinal).Replace("\u2028", "\\u2028", StringComparison.Ordinal);
        var line = Assert.Single(result.Stdout.Split('\n'), text => text.Contains(tree.Replace("\n", "\\u000a", StringComparison.Ordinal), StringComparison.Ordinal));
        Assert.Contains(branch == null ? "detached HEAD" : $"branch refs/heads/{branch}", line);
        Assert.Contains("remote branch is left was not checked", line);
        Assert.Contains("T3's worktree folder", line);
        Assert.Equal(before, Targets());
        Assert.Empty(ArchiveIds());
        Assert.Equal("not committed\n", File.ReadAllText(Path.Combine(tree, "draft.txt")));
    }

    // The main checkout is on another branch, so nothing but these rules stands between the default branch and its deletion.
    [SkippableTheory]
    [Trait("Job", "trap: DYD-1261 archive branch and archive worktree deleted master in a repository with no remote whenever the main checkout stood on another branch")]
    [InlineData("master", null, null, "protected")]
    [InlineData("main", null, null, "protected")]
    [InlineData("master", "main", null, "protected")]
    [InlineData("trunk", null, null, "cannot be told")]
    [InlineData("trunk", "main", null, "cannot be told")]
    [InlineData("trunk", null, "trunk", "protected")]
    [InlineData("master", null, "trunk", null)]
    public async Task TheDefaultBranchOfALocalRepository_IsNotArchived(string named, string? usersDefault, string? ownDefault, string? refusal)
    {
        Git("branch", "-m", "main", named);
        Git("switch", "-q", "-c", "work");
        if (usersDefault != null)
            File.AppendAllText(Path.Combine(Host.Variables["HOME"]!, ".gitconfig"), $"[init]\n\tdefaultBranch = {usersDefault}\n");
        if (ownDefault != null)
        {
            if (ownDefault != named)
                Git("branch", ownDefault);
            Git("config", "--local", "init.defaultBranch", ownDefault);
        }
        var before = Targets();

        var branch = await DydoAsync("archive", "branch", named);

        if (refusal == null)
        {
            branch.AssertSuccess();
            return;
        }
        branch.AssertExitCode(2);
        Assert.Contains(refusal, branch.Stdout);
        Assert.EndsWith("; nothing was changed", branch.Stdout.Trim());
        Assert.Equal(before, Targets());
        var tree = Path.Combine(Host.Scratch, "trees", named);
        Git("worktree", "add", "-q", tree, named);
        (await DydoAsync("archive", "worktree", tree)).AssertExitCode(2);
        Assert.True(Directory.Exists(tree));
        Assert.Empty(ArchiveIds());
    }

    // Upstream is the selected remote in every row; only what origin answers, or that it does not, tells about trunk.
    [SkippableTheory]
    [InlineData("origin/HEAD is unset", "it is the default branch of origin")]
    [InlineData("origin/HEAD is out of date", "it is the default branch of origin")]
    [InlineData("origin was never fetched", "it is the default branch of origin")]
    [InlineData("origin does not answer", "it may be the default branch of origin, which did not answer")]
    [InlineData("origin names none", "it may be the default branch of origin, which names none")]
    [InlineData("the branch tracks upstream", "it is the default branch of origin")]
    [Trait("Job", "trap: DYD-3960 and DYD-4001 blocker 2, archive branch with another remote selected passed every default-branch check while origin/HEAD was unset or out of date")]
    public async Task ABranchThatMayBeAnotherRemotesDefault_IsRefused(string state, string reason)
    {
        var origin = GitHubRemote("origin", "owner/repo");
        GitHubRemote("upstream", "upstream/repo");
        Git("switch", "-q", "-c", "trunk");
        Git("push", "-q", "origin", "trunk");
        GitIn(origin, "symbolic-ref", "HEAD", "refs/heads/trunk");
        Git("switch", "-q", "-c", "work");
        if (state.EndsWith("out of date", StringComparison.Ordinal))
            Git("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/main");
        else
            Git("branch", "-D", "main");
        switch (state)
        {
            case "origin was never fetched":
                Git("update-ref", "-d", "refs/remotes/origin/trunk");
                Git("update-ref", "-d", "refs/remotes/origin/main");
                break;
            case "origin does not answer":
                Directory.Move(origin, origin + ".away");
                break;
            case "origin names none":
                GitIn(origin, "symbolic-ref", "HEAD", "refs/heads/never-made");
                break;
            case "the branch tracks upstream":
                Git("config", "branch.trunk.remote", "upstream");
                break;
        }
        var before = Targets();

        string[] remote = state == "the branch tracks upstream" ? [] : ["--remote", "upstream"];
        var result = await DydoAsync(["archive", "branch", "trunk", .. remote]);

        result.AssertExitCode(2);
        Assert.Contains(reason, result.Stdout);
        Assert.Equal(before, Targets());
    }

    // origin's default moved from main to trunk and kept main, which is ordinary now, but origin/HEAD here still says main.
    [SkippableFact]
    [Trait("Job", "trap: DYD-3837 the refusal of a branch an old origin/HEAD names told to set init.defaultBranch, after which it came back word for word")]
    public async Task TheAdviceOnAFormerDefault_Works()
    {
        var origin = GitHubRemote("origin", "owner/repo");
        Git("push", "-q", "origin", "main:refs/heads/trunk");
        Git("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/main");
        GitIn(origin, "symbolic-ref", "HEAD", "refs/heads/trunk");
        Git("switch", "-q", "-c", "work");

        var refused = await DydoAsync("archive", "branch", "--dry-run", "main");
        Git("fetch", "-q", "origin");
        Git("remote", "set-head", "origin", "--auto");
        var after = await DydoAsync("archive", "branch", "--dry-run", "main");

        Assert.Contains("git fetch origin, then git remote set-head origin --auto", refused.Stdout);
        Assert.DoesNotContain("default", after.Stdout);
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-3835 the tips archive list names and the note on another upstream printed names raw, which could reorder the line")]
    public async Task ANameThatReordersALine_IsPrintedAsItsCode()
    {
        Git("branch", "bidi\u202exyz");
        Git("config", "branch.bidi\u202exyz.merge", "refs/heads/other\u202exyz");

        var archived = await DydoAsync("archive", "branch", "bidi\u202exyz");
        var listed = await DydoAsync("archive", "list");

        archived.AssertSuccess();
        Assert.Contains("other\\u202exyz", archived.Stdout);
        Assert.Contains("logs/refs/heads/bidi\\u202exyz", listed.Stdout);
        Assert.DoesNotContain('\u202e', archived.Stdout + listed.Stdout);
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1261 a read-only folder, as Go's module cache makes, stopped archive worktree every time")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task AReadOnlyFolder_DoesNotStopTheRemoval_OrTheRestore()
    {
        var tree = Worktree("topic");
        var folder = Directory.CreateDirectory(Path.Combine(tree, "module")).FullName;
        File.WriteAllText(Path.Combine(folder, "f.go"), "only here\n");
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();

        Assert.False(Directory.Exists(tree));
        Assert.Empty(Directory.GetDirectories(ArchiveRoot, ".proof-*"));
        (await DydoAsync("archive", "restore", Assert.Single(ArchiveIds()))).AssertSuccess();
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(tree, "module", "f.go")));
        File.SetUnixFileMode(Path.Combine(tree, "module"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    [SkippableFact]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (T3 settings retain only their own roots; an ordinary worktree beside them is archived)")]
    public async Task T3SettingsNamingAnotherRoot_LeaveAnOrdinaryWorktreeArchivable()
    {
        var tree = Worktree("topic");
        T3Settings(new JsonObject
        {
            ["worktreesDirectory"] = Path.Combine(Host.Scratch, "t3-elsewhere"),
            ["previousWorktreesDirectories"] = new JsonArray(Path.Combine(Host.Scratch, "t3-before")),
        });

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();

        Assert.False(Directory.Exists(tree));
        Assert.Single(ArchiveIds());
    }

    private (string From, string[] Args, string? Tree) Arrange(string target)
    {
        switch (target)
        {
            case "main worktree":
                // Detached: its branch would be the authoritative default, which a rule of its own protects.
                Git("switch", "-q", "--detach");
                return (Worktree("other"), ["archive", "worktree", TestDir], TestDir);
            case "branch of the main worktree":
                Git("switch", "-q", "-c", "work");
                return (TestDir, ["archive", "branch", "work"], null);
            case "current worktree":
            {
                var tree = Worktree("topic");
                return (tree, ["archive", "worktree", tree], tree);
            }
            case "locked worktree":
            {
                var tree = Worktree("topic");
                Git("worktree", "lock", tree);
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "missing worktree":
            {
                var tree = Worktree("topic");
                Directory.Delete(tree, recursive: true);
                return (TestDir, ["archive", "worktree", tree], null);
            }
            case "busy worktree":
            {
                var tree = Worktree("topic");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "branch checked out elsewhere":
                return (TestDir, ["archive", "branch", "topic"], Worktree("topic"));
            case "local default branch":
                Git("switch", "-q", "--detach");
                return (TestDir, ["archive", "branch", "main"], null);
            case "configured default branch":
                Git("config", "init.defaultBranch", "trunk");
                Branch("trunk");
                return (TestDir, ["archive", "branch", "trunk"], null);
            case "worktree under a .t3/worktrees folder":
            {
                var tree = Path.Combine(Host.Scratch, "elsewhere", ".t3", "worktrees", "project", "topic");
                Git("worktree", "add", "-q", "-b", "topic", tree);
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "worktree under the T3 settings' root":
                T3Settings(new JsonObject { ["worktreesDirectory"] = Path.Combine(Host.Scratch, "trees") });
                return WorktreeRow();
            case "worktree under a previous T3 root":
                T3Settings(new JsonObject { ["previousWorktreesDirectories"] = new JsonArray(Path.Combine(Host.Scratch, "trees")) });
                return WorktreeRow();
            case "worktree under T3CODE_HOME":
            {
                var home = Path.Combine(Host.Scratch, "t3-home");
                Environment.SetEnvironmentVariable("T3CODE_HOME", home);
                var tree = Path.Combine(home, "worktrees", "topic");
                Git("worktree", "add", "-q", "-b", "topic", tree);
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "unreadable T3 settings":
                WriteT3Settings("{ not json");
                return WorktreeRow();
            default:
                throw new ArgumentOutOfRangeException(nameof(target), target, null);
        }
    }

    private (string, string[], string?) WorktreeRow()
    {
        var tree = Worktree("topic");
        return (TestDir, ["archive", "worktree", tree], tree);
    }

    private void T3Settings(JsonObject settings) => WriteT3Settings(settings.ToJsonString());

    private void WriteT3Settings(string text)
    {
        var folder = Path.Combine(Host.Home, ".t3", "userdata");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"), text);
    }

    // A process whose working folder is inside the worktree, as a shell or editor left there would be.
    private static Process Busy(string tree)
    {
        var start = new ProcessStartInfo("/bin/sleep", "120") { WorkingDirectory = tree, UseShellExecute = false };
        return Process.Start(start) ?? throw new InvalidOperationException("the busy process did not start");
    }
}
