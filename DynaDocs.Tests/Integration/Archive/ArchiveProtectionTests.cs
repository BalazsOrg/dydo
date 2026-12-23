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

    [Theory]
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

    [Theory]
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

    [Fact]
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
