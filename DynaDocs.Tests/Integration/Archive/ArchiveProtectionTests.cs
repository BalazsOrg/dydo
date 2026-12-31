namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ArchiveProtectionTests : ArchiveCaseBase
{
    public static TheoryData<string> Protected =>
    [
        "main worktree", "current worktree", "locked worktree", "missing worktree", "busy worktree",
        "branch checked out elsewhere", "branch of the main worktree", "local default branch", "configured default branch",
        "unreadable T3 settings",
    ];

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (protected targets are refused before anything changes)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (protected targets are refused before anything changes)")]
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
    [Feature("dydo.archive"), EndToEndTest, Contract("owner decision of 24 December 2026 (every archive command that removes worktrees answers that T3 cleans its own up, so no agent asks the user to delete one; it succeeds, changes nothing and says so)")]
    [Trait("Job", "contract: DYD-1216 owner decision of 24 December 2026 (every archive command that removes worktrees answers that T3 cleans its own up, so no agent asks the user to delete one; it succeeds, changes nothing and says so)")]
    [InlineData("archive worktree", "a .t3/worktrees folder")]
    [InlineData("archive worktree --dry-run", "the settings' root")]
    [InlineData("archive worktree", "the current directory")]
    [InlineData("archive worktree", "a .t3/worktrees folder, settings unreadable")]
    [InlineData("archive clean", "a previous root")]
    [InlineData("archive clean --dry-run", "T3CODE_HOME")]
    [InlineData("archive clean", "the current directory")]
    [InlineData("archive clean", "a name that breaks the line")]
    [InlineData("clean", "a .t3/worktrees folder")]
    public async Task AT3Worktree_IsLeftToT3_AndTheAnswerSaysSo(string command, string where)
    {
        var tree = T3Worktree(where);
        File.WriteAllText(Path.Combine(tree, "draft.txt"), "not committed\n");
        var (files, before) = (TreeState.Of(tree), Targets());

        var result = await DydoInAsync(where == "the current directory" ? tree : TestDir, [.. command.Split(' '), tree]);

        result.AssertSuccess();
        var shown = tree.Replace("\n", "\\u000a", StringComparison.Ordinal);
        Assert.Equal(
            [
                $"{shown} is a T3 worktree: left as it is, nothing archived or removed.",
                $"{shown} has uncommitted changes, and T3 keeps a worktree while it has any: commit what is worth keeping.",
                "T3 cleans its worktrees up by itself. There is nothing for you to do; never ask the user to delete one.",
            ],
            result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.Equal(before, Targets());
        Assert.Equal(files, TreeState.Of(tree));
        Assert.Empty(ArchiveIds());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("archive branch on a branch a T3 worktree holds exits 2 and says that T3 cleans the worktree up, so no agent asks the user to delete it; a worktree that is not T3's keeps the plain message")]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Job", "contract: DYD-4227 (archive branch on a branch a T3 worktree holds exits 2 and says that T3 cleans the worktree up, so no agent asks the user to delete it; a worktree that is not T3's keeps the plain message)")]
    public async Task ABranchAWorktreeHolds_IsRefused_AndSaysWhenTheWorktreeIsT3s(bool t3)
    {
        var tree = t3 ? T3Worktree("a .t3/worktrees folder") : Worktree("topic");
        var before = Targets();

        var result = await DydoAsync("archive", "branch", "topic");

        result.AssertExitCode(2);
        Assert.Equal(
            t3
                ? $"archive: Branch topic is checked out in the T3 worktree {tree}. T3 cleans that worktree up by itself; never ask the user to delete it. "
                    + "Leave this branch for later, or archive others; nothing was changed"
                : "archive: Branch is checked out elsewhere; nothing was changed",
            result.Stdout.Trim());
        Assert.Equal(before, Targets());
        Assert.Empty(ArchiveIds());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("archive branch and archive worktree deleted master in a repository with no remote whenever the main checkout stood on another branch")]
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

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("archive branch with another remote selected passed every default-branch check while origin/HEAD was unset or out of date")]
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

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("the refusal of a branch an old origin/HEAD names told to set init.defaultBranch, after which it came back word for word")]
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
    [Feature("dydo.archive"), EndToEndTest, Trap("while a remote whose default was never known did not answer, every branch was refused, and nothing said how to settle that without it")]
    [Trait("Job", "trap: DYD-4683 while a remote whose default was never known did not answer, every branch was refused, and nothing said how to settle that without it")]
    public async Task TheAdviceOnARemoteThatIsAway_Works()
    {
        GitHubRemote("origin", "owner/repo");
        var upstream = GitHubRemote("upstream", "upstream/repo");
        Git("fetch", "-q", "upstream", "main");
        Git("remote", "set-head", "upstream", "--delete");
        Directory.Move(upstream, upstream + ".away");
        Branch("topic");

        var refused = await DydoAsync("archive", "branch", "--dry-run", "topic", "--remote", "origin");
        Git("remote", "set-head", "upstream", "main");
        var after = await DydoAsync("archive", "branch", "--dry-run", "topic", "--remote", "origin");

        Assert.Contains("or name its default, if that has a copy here: git remote set-head upstream <branch>", refused.Stdout);
        Assert.DoesNotContain("default", after.Stdout);
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("the tips archive list names and the note on another upstream printed names raw, which could reorder the line")]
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
    [Feature("dydo.archive"), EndToEndTest, Trap("a read-only folder, as Go's module cache makes, stopped archive worktree every time")]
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
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (T3 settings retain only their own roots; an ordinary worktree beside them is archived)")]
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
            case "unreadable T3 settings":
            {
                WriteT3Settings("{ not json");
                var tree = Worktree("topic");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(target), target, null);
        }
    }

    private string T3Worktree(string where)
    {
        var folder = Path.Combine(Host.Scratch, "elsewhere", ".t3", "worktrees", "project");
        switch (where)
        {
            case "the settings' root":
                T3Settings(new JsonObject { ["worktreesDirectory"] = Path.Combine(Host.Scratch, "trees") });
                return Worktree("topic");
            case "a previous root":
                T3Settings(new JsonObject { ["previousWorktreesDirectories"] = new JsonArray(Path.Combine(Host.Scratch, "trees")) });
                return Worktree("topic");
            case "T3CODE_HOME":
                Environment.SetEnvironmentVariable("T3CODE_HOME", Path.Combine(Host.Scratch, "t3-home"));
                folder = Path.Combine(Host.Scratch, "t3-home", "worktrees");
                break;
            case "a .t3/worktrees folder, settings unreadable":
                WriteT3Settings("{ not json");
                break;
        }
        var tree = Path.Combine(folder, where == "a name that breaks the line" ? "line\nbreak" : "topic");
        Git("worktree", "add", "-q", "-b", "topic", tree);
        return tree;
    }

    private void T3Settings(JsonObject settings) => WriteT3Settings(settings.ToJsonString());

    private void WriteT3Settings(string text)
    {
        var folder = Path.Combine(Host.Home, ".t3", "userdata");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"), text);
    }

    private static Process Busy(string tree)
    {
        var start = new ProcessStartInfo("/bin/sleep", "120") { WorkingDirectory = tree, UseShellExecute = false };
        return Process.Start(start) ?? throw new InvalidOperationException("the busy process did not start");
    }
}
