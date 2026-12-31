namespace DynaDocs.Tests.Integration.GuardRoutes;

using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

public sealed partial class GuardRoutesPrTreeTests
{
    // ---- R12: a call naming its branch ----

    // Expected: "allow", or the refusal's Checked trees as tree=clean|dirty, or missing:BRANCH for a
    // branch no worktree holds, or stale:TREE for one git lists but cannot open. A value that only
    // looks like a head flag, or a head flag before the verb, names no branch: the call's own dirty
    // tree is checked (trap: DYD-391).
    public static TheoryData<string, string, string> NamedBranches => new()
    {
        // Two holders whose paths differ only in case are two trees where the scratch filesystem
        // keeps both (trap: DYD-391); where it aliases them (Windows, default macOS), WT is wt2.
        { "case-only holders, WT dirty", "gh pr ready topic", "wt=clean WT=dirty" },
        { "main dirty, wt clean", $"gh --head topic pr create {Reviewed}", "main=dirty" },
        { "main dirty, wt clean", $"gh -H topic pr create {Reviewed}", "main=dirty" },
        { "main dirty, wt clean", $"gh pr create --title -H topic {Reviewed}", "main=dirty" },
        { "main dirty, wt clean", "gh pr create --title=x --body --head topic", "main=dirty" },
        { "main dirty, wt clean", $"gh pr create --head topic {Reviewed}", "allow" },
        { "main dirty, wt clean", $"gh pr create -H topic {Reviewed}", "allow" },
        { "main dirty, wt clean", $"gh pr create --head=topic {Reviewed}", "allow" },
        { "main dirty, wt clean", $"gh pr create --head acme:topic {Reviewed}", "allow" },
        { "main dirty, wt clean", "gh pr ready topic", "allow" },
        { "main dirty, wt clean", "gh api repos/acme/lc/pulls -f head=topic -f title=t", "allow" },
        { "main dirty, wt clean", "gh api repos/acme/lc/pulls -f head=acme:topic -f title=t", "allow" },
        { "main dirty, wt clean", "gh pr ready 12", "main=dirty" },
        { "main dirty, wt clean", "gh pr ready topic && gh pr ready feature", "wt=clean main=dirty" },
        { "main dirty, wt clean", $"gh pr create --head nope {Reviewed}", "missing:nope" },
        { "main dirty, wt clean", "gh pr ready nope", "missing:nope" },
        { "main clean, wt dirty", "gh pr ready 12", "allow" },
        { "main clean, wt dirty", $"gh pr create --head topic {Reviewed}", "wt=dirty" },
        { "main clean, wt dirty", "gh pr ready topic", "wt=dirty" },
        { "main clean, wt dirty", "gh api repos/acme/lc/pulls -f head=topic -f title=t", "wt=dirty" },
        { "main clean, wt ahead", "gh pr ready topic", "wt=dirty" },
        { "two holders, wt2 dirty", "gh pr ready topic", "wt=clean wt2=dirty" },
        { "wt stale", "gh pr ready topic", "stale:wt" },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a call naming its branch is checked in every worktree holding it instead, refused when none has it or one cannot be opened, and the refusal names every tree checked, the clean ones marked clean; trap: a value that only looked like --head, or a head flag before the verb, picked a clean worktree for a dirty tree's call, and holders differing only in case were checked as one")]
    [Trait("Job", "contract: guard-system-enforcement.md a call naming its branch is checked in every worktree holding it instead, refused when none has it or one cannot be opened, and the refusal names every tree checked, the clean ones marked clean; trap: DYD-391 a value that only looked like --head, or a head flag before the verb, picked a clean worktree for a dirty tree's call, and holders differing only in case were checked as one")]
    [MemberData(nameof(NamedBranches))]
    public async Task NamedBranch_IsCheckedInEveryTreeHoldingIt(string arrangement, string command, string expected)
    {
        await Checkout();
        Worktree();
        switch (arrangement)
        {
            case "main dirty, wt clean": Dirty(); break;
            case "main clean, wt dirty": Dirty("wt"); break;
            case "main clean, wt ahead": Dirty("wt"); Commit(Wt, "ahead"); break;
            case "two holders, wt2 dirty":
                Git(TestDir, "worktree", "add", "-q", "--force", Tree("wt2"), "topic");
                Dirty("wt2");
                break;
            case "case-only holders, WT dirty":
                // wt exists now; WT resolving to it means this filesystem ignores case.
                var second = Directory.Exists(Tree("WT")) ? "wt2" : "WT";
                expected = expected.Replace("WT=", $"{second}=", StringComparison.Ordinal);
                Git(TestDir, "worktree", "add", "-q", "--force", Tree(second), "topic");
                Dirty(second);
                break;
            case "wt stale": DynaDocs.Services.LinkSafeDelete.DeleteTree(Wt); break;
        }

        var result = await Call(command);

        var label = $"{arrangement}: {command}";
        if (expected == "allow")
        {
            Assert.True(result.IsPreToolUseAllowed, $"{label}: expected an allow\n{result.Stderr}");
            return;
        }
        Assert.True(Decision(result) == "deny", $"{label}: expected a refusal\n{result.Stderr}");
        if (expected.StartsWith("missing:", StringComparison.Ordinal))
        {
            Assert.Contains($"branch {expected["missing:".Length..]}", result.Stderr);
            return;
        }
        if (expected.StartsWith("stale:", StringComparison.Ordinal))
        {
            Assert.Contains(Tree(expected["stale:".Length..]), result.Stderr);
            Assert.DoesNotContain(Tree(expected["stale:".Length..]) + " (clean", result.Stderr);
            return;
        }
        var want = expected.Split(' ').Select(t => t.Split('=')).ToDictionary(t => Tree(t[0]), t => t[1] == "clean");
        Assert.Equal(want.OrderBy(t => t.Key), CheckedTrees(result.Stderr).OrderBy(t => t.Key));
        Assert.Contains(AsksForPrReady, result.Stderr);
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a branch holder whose dydo.json does not parse is refused, not let through by a throw in the fail-open guard")]
    [Trait("Job", "trap: DYD-1743 a branch holder whose dydo.json does not parse is refused, not let through by a throw in the fail-open guard")]
    public async Task BranchHolderWithAnUnparsableDydoJson_IsRefused()
    {
        await Checkout();
        Worktree();
        Dirty();
        Directory.CreateDirectory(Path.Combine(Wt, "manual"));
        File.WriteAllText(Path.Combine(Wt, "manual", "index.md"), "# Index\n");
        File.WriteAllText(Path.Combine(Wt, "dydo.json"), """{"structure": {"root": "manual"},""");
        Commit(Wt, "malformed config");
        Git(Wt, "push", "-q", "origin", "topic");

        var result = await Call("gh pr ready topic");

        AssertTreeRefusal(result, Wt, "malformed dydo.json in the holder");
        Assert.False(CheckedTrees(result.Stderr)[Wt], result.Stderr);
    }

    // ---- R13: a repository other than the tree's origin ----

    public static TheoryData<string, string, bool> Repositories => new()
    {
        { Origin, "gh pr ready 12 -R Acme/LC", false },
        { Origin, "gh pr ready 12 -R acme/lc", false },
        { Origin, "gh pr ready 12 --repo https://github.com/acme/lc.git", false },
        { Origin, "gh pr ready 12 -R git@github.com:Acme/LC.git", false },
        { Origin, "gh pr ready 12 -R GitHub.com/ACME/lc", false },
        { Origin, "gh pr ready 12 -R ssh://git@GITHUB.COM/acme/LC.git", false },
        { Origin, "gh pr ready 12 -R other/lc", true },
        { Origin, "gh pr ready 12 -R acme/lc-docs", true },
        { Origin, "gh pr ready 12 -R ghe.example.com/acme/lc", true },
        { "git@github.com:acme/lc.git", "gh pr ready 12 -R Acme/LC", false },
        { "https://ghe.example.com/acme/lc.git", "gh pr ready 12 -R acme/lc", true },
        { "https://ghe.example.com/acme/lc.git", "gh pr ready 12 -R ghe.example.com/acme/lc", false },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a call on a repository other than the tree's origin, by host, owner and name (case and .git aside, github.com when none is named), is refused: run it from that repo's checkout; trap: a call on another repository was checked against this tree")]
    [Trait("Job", "contract: guard-system-enforcement.md a call on a repository other than the tree's origin, by host, owner and name (case and .git aside, github.com when none is named), is refused: run it from that repo's checkout; trap: DYD-391 a call on another repository was checked against this tree")]
    [MemberData(nameof(Repositories))]
    public async Task ForeignRepository_IsRefused(string origin, string command, bool refused)
    {
        await Checkout(origin);

        var result = await Call(command);

        Assert.True(Decision(result) == (refused ? "deny" : "allow"), $"origin {origin}: {command}\n{result.Stderr}");
        if (refused) Assert.Contains(FromThatCheckout, result.Stderr);
    }

    // ---- R14: the repository gh picks ----

    public static TheoryData<string?, string, bool> PickedRepositories => new()
    {
        { null, "gh pr ready https://github.com/other/x/pull/12 -R acme/lc", true },
        { null, "gh pr ready https://GitHub.com/acme/LC/pull/12 -R other/x", false },
        { null, "gh -R other/x pr ready 12 --repo acme/lc", false },
        { null, "gh -R acme/lc pr ready 12 --repo other/x", true },
        { null, "gh pr ready 12 -R other/x --repo acme/lc", false },
        { null, "gh pr ready 12 --repo acme/lc -R other/x", true },
        { null, "GH_REPO=other/x gh pr ready 12", true },
        { null, "GH_REPO=other/x gh pr ready 12 -R acme/lc", false },
        { "other/x", "gh pr ready 12", true },
        { "acme/lc", "gh pr ready 12", false },
        { "acme/lc", "GH_REPO=other/x gh pr ready 12", true },
        { "other/x", "GH_REPO=acme/lc gh pr ready 12", false },
        { "other/x", "env -u GH_REPO gh pr ready 12", false },
        { "other/x", "env --unset=GH_REPO gh pr ready 12", false },
        { "other/x", "env --unset GH_REPO gh pr ready 12", false },
        { "other/x", "env -i gh pr ready 12", false },
        { "other/x", "GH_REPO= gh pr ready 12", false },
        { "other/x", "env -u GH_REPO GH_REPO=other/y gh pr ready 12", true },
        { null, "GH_REPO=other/y env -u GH_REPO gh pr ready 12", false },
        { "other/x", "env -i GH_REPO=other/y gh pr ready 12", true },
        { null, "gh api --hostname ghe.example.com repos/acme/lc/pulls -f title=t", true },
        { null, "gh api --hostname github.com repos/acme/lc/pulls -f title=t", false },
        { null, "gh api https://ghe.example.com/api/v3/repos/acme/lc/pulls -f title=t", true },
        { null, "gh api https://api.github.com/repos/Acme/LC/pulls -f title=t", false },
        { null, "gh api repos/{owner}/{repo}/pulls -f title=t", false },
        { null, "gh api repos/{owner}/lc/pulls -f title=t", false },
        { null, "gh api repos/acme/{repo}/pulls -f title=t", false },
        { null, "gh api repos/{owner}/other/pulls -f title=t", true },
        { null, "gh api repos/other/{repo}/pulls -f title=t", true },
        { "acme/zz", "gh api repos/{owner}/lc/pulls -f title=t", false },
        { "other/x", "gh api repos/{owner}/lc/pulls -f title=t", true },
        { "other/lc", "gh api repos/acme/{repo}/pulls -f title=t", false },
        { "acme/other", "gh api repos/acme/{repo}/pulls -f title=t", true },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md the repository is the one gh picks: a gh pr ready URL, the last -R/--repo, an inline then an inherited GH_REPO with env -u, env -i and GH_REPO= applied left to right; for gh api the endpoint's host, a lone {owner} or {repo} from GH_REPO or the origin; trap: an inherited GH_REPO was ignored, so a call on another repository was checked against this tree")]
    [Trait("Job", "contract: guard-system-enforcement.md the repository is the one gh picks: a gh pr ready URL, the last -R/--repo, an inline then an inherited GH_REPO with env -u, env -i and GH_REPO= applied left to right; for gh api the endpoint's host, a lone {owner} or {repo} from GH_REPO or the origin; trap: DYD-391 an inherited GH_REPO was ignored, so a call on another repository was checked against this tree")]
    [MemberData(nameof(PickedRepositories))]
    public async Task RepositoryGhPicks_DecidesTheForeignRefusal(string? inherited, string command, bool refused)
    {
        await Checkout();
        // The base restores GH_REPO when the case ends.
        Environment.SetEnvironmentVariable("GH_REPO", inherited);

        var result = await Call(command);

        Assert.True(Decision(result) == (refused ? "deny" : "allow"), $"GH_REPO={inherited}: {command}\n{result.Stderr}");
        if (refused) Assert.Contains(FromThatCheckout, result.Stderr);
    }

    // ---- R15: outside git ----

    public static TheoryData<Lane, string> OutsideGitCalls => new()
    {
        { Lane.Bash, "gh pr ready 12" },
        { Lane.Worker, "gh pr ready 12" },
        { Lane.Bash, "gh pr ready 12 -R other/x" },
        { Lane.Bash, "bash -c 'gh pr ready 12'" },
        { Lane.Worker, "bash -c 'gh pr ready 12'" },
        { Lane.Bash, "pwsh -EncodedCommand ZwBoACAAcAByACAAcgBlAGEAZAB5AA==" },
        { Lane.CodexArgv, "pwsh -Command gh pr ready 12" },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a directory outside git is allowed, wrapped call or not")]
    [Trait("Job", "contract: guard-system-enforcement.md a directory outside git is allowed, wrapped call or not")]
    [MemberData(nameof(OutsideGitCalls))]
    public async Task OutsideGit_APrCallIsAllowed(Lane lane, string command)
    {
        await InitProjectAsync("none");
        // git stops above the project, so a checkout around the temp folder cannot make it a tree.
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", Path.GetDirectoryName(TestDir));
        try
        {
            Assert.False(GitRunnerInside(TestDir), "the project should be outside git");

            var result = await Call(command, lane);

            Assert.True(result.IsPreToolUseAllowed, $"{lane}: {command}\n{result.Stderr}");
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", null);
        }
    }

    private static bool GitRunnerInside(string directory) =>
        DynaDocs.Services.GitRunner.Run(directory, "rev-parse", "--is-inside-work-tree").Ok;

    // ---- R16: the refusal ----

    // Each refusal in each lane, with the review-block warn unarmed and armed by a warned first try.
    public static TheoryData<string, Lane, bool> Refusals => new()
    {
        { "dirty tree", Lane.Bash, false },
        { "dirty tree", Lane.Worker, false },
        { "foreign repository", Lane.Bash, false },
        { "foreign repository", Lane.Worker, false },
        { "dirty tree", Lane.Bash, true },
        { "dirty tree", Lane.Worker, true },
        { "foreign repository", Lane.Bash, true },
        { "foreign repository", Lane.Worker, true },
    };

    // Unarmed, three refused tries: an odd count, so a refusal that armed and spent the warn in turn
    // would leave it armed and the ready tree's first try would pass unwarned.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md the refusal names what failed, and the tree refusal asks for dydo pr-ready; a hard block refuses every try; trap: a hard block armed or spent the review-block warn on the same call")]
    [Trait("Job", "contract: guard-system-enforcement.md the refusal names what failed, and the tree refusal asks for dydo pr-ready; a hard block refuses every try; trap: DYD-386 a hard block armed or spent the review-block warn on the same call")]
    [MemberData(nameof(Refusals))]
    public async Task Refusal_RepeatsOnEveryTry_AndLeavesTheReviewWarnUntouched(string refusal, Lane lane, bool armed)
    {
        const string command = "gh pr create --fill";
        await Checkout();
        if (armed)
        {
            var warned = await Call(command, lane);
            Assert.True(Decision(warned) == "deny", $"the ready tree's first try should meet the review-block warn\n{warned.Stderr}");
            Assert.Contains("review block", warned.Stderr);
        }
        if (refusal == "dirty tree") Dirty();
        else Environment.SetEnvironmentVariable("GH_REPO", "other/x");

        for (var attempt = 1; attempt <= (armed ? 1 : 3); attempt++)
        {
            var result = await Call(command, lane);
            Assert.True(Decision(result) == "deny", $"try {attempt}: expected a refusal\n{result.Stderr}");
            Assert.DoesNotContain("review block", result.Stderr);
            if (refusal == "dirty tree")
            {
                AssertTreeRefusal(result, TestDir, $"try {attempt}");
                Assert.Matches(@"untracked.*wip\.txt", result.Stderr);
            }
            else
            {
                Assert.Contains(FromThatCheckout, result.Stderr);
                Assert.Contains("other/x", result.Stderr);
            }
        }

        if (refusal == "dirty tree") File.Delete(Path.Combine(TestDir, "wip.txt"));
        else Environment.SetEnvironmentVariable("GH_REPO", null);

        if (armed)
        {
            var retry = await Call(command, lane);
            Assert.True(retry.IsPreToolUseAllowed, $"the armed warn's identical retry should pass at once\n{retry.Stderr}");
            return;
        }
        var first = await Call(command, lane);
        Assert.True(Decision(first) == "deny", $"the ready tree's first try should meet the review-block warn\n{first.Stderr}");
        Assert.Contains("review block", first.Stderr);
        Assert.True((await Call(command, lane)).IsPreToolUseAllowed, "the warn's retry should pass");
    }
}
