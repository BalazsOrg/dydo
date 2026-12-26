namespace DynaDocs.Tests.Integration.GuardRoutes;

/// <summary>
/// Raw worktree removal (dydo/understand/guard-system-bash.md §1): every <c>git worktree remove</c>
/// form and a recursive delete of a worktree itself are refused on every try, at the top level and
/// from a sub-agent, with the refusal naming <c>dydo archive worktree</c>; a delete inside a tree,
/// <c>dydo clean</c> and <c>dydo archive</c> pass. The archive rebuild's <c>ArchiveGuardTests</c>
/// already refuses plain, <c>-f</c> and <c>--force</c> removal once each and passes <c>dydo archive</c>
/// in the worker lane; these rows cover what it leaves: the repeated force flag, the quoted
/// <c>git -C</c>, the recursive deletes, the T3 depth, the retry, and <c>dydo clean</c>.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesWorktreeRemovalTests : GuardRoutesL6CaseBase
{
    // The refusal's words, as the spec gives them: run, from outside the tree, dydo archive worktree
    // <path> (--dry-run first).
    private const string ArchiveHint = "dydo archive worktree <path> (--dry-run first)";

    private static readonly string[] BashReadLanes = ["claude-bash", "codex-shell", "codex-exec", "codex-argv"];
    private static readonly string[] PowerShellReadLanes = ["claude-powershell", "codex-shell"];

    public static TheoryData<string, string> RawRemovals => Join(
        Cross(BashReadLanes,
            "git worktree remove -ff .claude/worktrees/dyd-1",
            "git worktree remove -f -f .claude/worktrees/dyd-1",
            "git -C 'C:/My Repo' worktree remove -f x",
            "rm -rf .claude/worktrees/dyd-1",
            "rm -rf .claude/worktrees/dyd-1/",
            "rm -r .claude/worktrees",
            "rm --recursive worktrees/x",
            "rm .claude/worktrees/x -rf",
            "rm -rf /home/me/.t3/worktrees/DynaDocs",
            "rm -fr /home/me/.t3/worktrees/DynaDocs/t3-1",
            "rm -rf \"C:/repo/.claude/worktrees/my tree\"",
            "rm -rf 'C:/repo/.claude/worktrees/my tree/'",
            "rm -r -f \"/home/me/.t3/worktrees/Dyna Docs/my thread\"",
            "git status && rm -rf .claude/worktrees/dyd-1"),
        Cross(PowerShellReadLanes,
            "git -C \"C:\\My Repo\" worktree remove --force \"C:\\My Repo\\.claude\\worktrees\\x\"",
            "git -c core.longpaths=true -C \"C:\\My Repo\" worktree remove x --force",
            "Remove-Item -Recurse -Force C:\\repo\\.claude\\worktrees\\x",
            "Remove-Item 'C:\\repo\\.claude\\worktrees\\x' -Recurse",
            "ri -r .claude\\worktrees\\x",
            "rd /s /q C:\\repo\\.claude\\worktrees\\x",
            "Remove-Item -Recurse \"C:\\repo\\.claude\\worktrees\\my tree\"",
            "Remove-Item -Recurse -Force 'C:\\Users\\me\\.t3\\worktrees\\Dyna Docs\\my thread'"));

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md §1 every git worktree remove form and a recursive delete of a worktree are refused on every try, naming dydo archive worktree")]
    [MemberData(nameof(RawRemovals))]
    public async Task RawWorktreeRemoval_IsRefusedOnEveryTry_ForEveryCaller(string lane, string command)
    {
        await InitProjectAsync();

        foreach (var caller in new[] { null, SubAgent })
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                var reason = (await Shell(lane, command, caller)).AssertPreToolUseDenied();
                Assert.True(reason.Contains(ArchiveHint) && reason.Contains("outside the tree"),
                    $"{caller ?? "top level"}, try {attempt}: {reason}");
            }
    }

    // The plain forms the spec names: refused even outside a worktrees folder, also after a quoted
    // git -C, for every caller on every try, with the wording the forced forms get.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md §1 plain git worktree remove is refused on every try, even outside a worktrees folder and after a quoted git -C, saying to run dydo archive worktree from outside the tree; trap: DYD-3493 (it got the branch-deletion hint)")]
    [InlineData("claude-bash", "git worktree remove ../wt")]
    [InlineData("claude-powershell", "git -C \"C:\\My Repo\" worktree remove x")]
    [InlineData("claude-bash", "git -C 'C:/My Repo' worktree remove .claude/worktrees/x")]
    public async Task PlainWorktreeRemove_IsRefusedOnEveryTry_ForEveryCaller(string lane, string command)
    {
        await InitProjectAsync();

        foreach (var caller in new[] { null, SubAgent })
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                var reason = (await Shell(lane, command, caller)).AssertPreToolUseDenied();
                Assert.True(reason.Contains(ArchiveHint) && reason.Contains("outside the tree"), $"{caller ?? "top level"}, try {attempt}: {reason}");
            }
    }

    // A dydo.json from an older dydo can still carry the shipped text naming a command that never existed.
    // The guard knows that text by its words and drops it, so nobody is sent to "dydo worktree cleanup".
    [Fact]
    [Trait("Job", "contract: spec N10, CA20 (the guard's text about dydo worktree cleanup names dydo archive); trap: DYD-1261 rewording the stale text in the guard's own list would make the guard print it again from such a dydo.json")]
    public async Task TheStaleWorktreeCleanupText_IsNeverPrinted()
    {
        await InitProjectAsync();
        var path = Path.Combine(TestDir, "dydo.json");
        var config = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
        config["nudges"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject
        {
            ["pattern"] = "remove-the-tree",
            ["message"] = "Use dydo worktree cleanup instead of deleting worktree directories directly.",
            ["severity"] = "block",
        });
        File.WriteAllText(path, config.ToJsonString());

        var stale = await Shell("claude-bash", "remove-the-tree x", null);
        var removal = (await Shell("claude-bash", "rm -rf .claude/worktrees/dyd-1", null)).AssertPreToolUseDenied();

        Assert.True(stale.IsPreToolUseAllowed, stale.Stdout + stale.Stderr);
        Assert.Contains(ArchiveHint, removal);
        Assert.DoesNotContain("dydo worktree cleanup", stale.Stdout + stale.Stderr + removal);
    }

    public static TheoryData<string, string> SafeForms => Join(
        Cross(BashReadLanes,
            "dydo clean --dry-run",
            "dydo clean --all",
            "dydo clean .claude/worktrees/dyd-1",
            "dydo archive worktree .claude/worktrees/dyd-1 --dry-run",
            "git worktree prune",
            "rm -rf .claude/worktrees/dyd-1/bin",
            "rm -f .claude/worktrees/x/notes.txt",
            "rm -rf /home/me/.t3/worktrees/DynaDocs/t3-1/node_modules",
            "rm -rf \"C:/repo/.claude/worktrees/my tree/bin\"",
            "rm -rf /tmp/my-worktrees-backup"),
        Cross(PowerShellReadLanes,
            "Remove-Item -Force .claude\\worktrees\\x\\notes.txt",
            "Remove-Item -Recurse C:\\repo\\.claude\\worktrees\\dyd-1\\DynaDocs.Tests\\obj",
            "Remove-Item -Recurse 'C:\\Users\\me\\.t3\\worktrees\\Dyna Docs\\my thread\\bin'"));

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md §1 deleting inside a tree stays allowed; guard-system-hook.md dydo clean and dydo archive pass, in the worker lane too")]
    [MemberData(nameof(SafeForms))]
    public async Task DeleteInsideATree_AndDydoCleanOrArchive_Pass_ForEveryCaller(string lane, string command)
    {
        await InitProjectAsync();

        foreach (var caller in new[] { null, SubAgent })
        {
            var result = await Shell(lane, command, caller);
            Assert.True(result.IsPreToolUseAllowed, $"{caller ?? "top level"}: {result.Stdout}{result.Stderr}");
        }
    }
}
