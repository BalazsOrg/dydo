namespace DynaDocs.Tests.Integration.GuardRoutes;

using Dytest.TestTags;

public sealed partial class GuardRoutesMergeTests
{
    // ---- R30-R32: raw merges ----

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md gh pr merge is refused into any base, with --auto, -R/--repo before pr, gh under any path, case or .exe")]
    [Trait("Job", "contract: guard-system-enforcement.md gh pr merge is refused into any base, with --auto, -R/--repo before pr, gh under any path, case or .exe")]
    [InlineData("gh pr merge 5")]
    [InlineData("gh pr merge 5 --auto --merge")]
    [InlineData("gh pr merge --squash https://github.com/o/r/pull/5")]
    [InlineData("gh -R o/r pr merge 5")]
    [InlineData("gh --repo o/r pr merge 5")]
    [InlineData("gh pr -R o/r merge 5")]
    [InlineData("gh.exe pr merge 5")]
    [InlineData("/usr/local/bin/GH pr merge 5")]
    [InlineData("GH.EXE PR MERGE 5")]
    public async Task GhPrMerge_IsRefusedNamingDydoMerge(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Every, reasonParts: [NamesDydoMerge]));
    }

    // gh under a Windows path: only PowerShell keeps the backslashes.
    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md gh pr merge is refused into any base, with --auto, -R/--repo before pr, gh under any path, case or .exe")]
    [Trait("Job", "contract: guard-system-enforcement.md gh pr merge is refused into any base, with --auto, -R/--repo before pr, gh under any path, case or .exe")]
    public async Task GhPrMerge_UnderAWindowsPath_IsRefusedInPowerShell()
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(@"C:\Tools\GH.EXE pr merge 5", refused: true, Pwsh, reasonParts: [NamesDydoMerge]));
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md gh api on pulls/N/merge, pulls/N/merge-async or merges, as a path or a URL, with any method, is refused")]
    [Trait("Job", "contract: guard-system-enforcement.md gh api on pulls/N/merge, pulls/N/merge-async or merges, as a path or a URL, with any method, is refused")]
    [InlineData("gh api -X PUT repos/o/r/pulls/5/merge")]
    [InlineData("gh api --method PUT /repos/o/r/pulls/5/merge -f sha=abc")]
    [InlineData("gh api repos/o/r/pulls/5/merge")]
    [InlineData("gh api -X GET repos/o/r/pulls/5/merge")]
    [InlineData("gh api -X PUT 'repos/{owner}/{repo}/pulls/5/merge'")]
    [InlineData("gh api -X PUT repos/o/r/pulls/5/merge-async")]
    [InlineData("gh api repos/o/r/merges -f base=feature/x -f head=abc")]
    [InlineData("gh api -X PUT https://api.github.com/repos/o/r/pulls/5/merge")]
    [InlineData("gh api 'https://api.github.com/repos/o/r/pulls/5/merge?x=1'")]
    [InlineData("gh api https://ghe.example.com/api/v3/repos/o/r/merges -f base=feature/x")]
    public async Task GhApiMergeEndpoint_IsRefusedNamingDydoMerge(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Every, reasonParts: [NamesDydoMerge]));
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md gh api graphql naming mergePullRequest, enablePullRequestAutoMerge or mergeBranch is refused")]
    [Trait("Job", "contract: guard-system-enforcement.md gh api graphql naming mergePullRequest, enablePullRequestAutoMerge or mergeBranch is refused")]
    [InlineData("gh api graphql -f 'query=mutation { mergePullRequest(input: {pullRequestId: \"PR_1\"}) { clientMutationId } }'")]
    [InlineData("gh api graphql -F 'query=mutation { enablePullRequestAutoMerge(input: {pullRequestId: \"PR_1\"}) { clientMutationId } }'")]
    [InlineData("gh api graphql --raw-field 'query=mutation { mergeBranch(input: {repositoryId: \"R_1\", base: \"main\", head: \"x\"}) { clientMutationId } }'")]
    [InlineData("gh api graphql '--raw-field=query=mutation{mergeBranch(input:{}){clientMutationId}}'")]
    public async Task GhApiGraphQlMergeField_IsRefusedNamingDydoMerge(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Every, reasonParts: [NamesDydoMerge]));
    }

    // ---- R33: default-branch changes ----

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a default-branch change, gh repo edit --default-branch or a gh api PATCH of repos/OWNER/REPO with default_branch, is refused as the user's")]
    [Trait("Job", "contract: guard-system-enforcement.md a default-branch change, gh repo edit --default-branch or a gh api PATCH of repos/OWNER/REPO with default_branch, is refused as the user's")]
    [InlineData("gh repo edit --default-branch feature/x")]
    [InlineData("gh repo edit o/r --default-branch=feature/x")]
    [InlineData("gh -R o/r repo edit --default-branch feature/x")]
    [InlineData("gh api -X PATCH repos/o/r -f default_branch=feature/x")]
    [InlineData("gh api --method=PATCH /repos/o/r -F default_branch=feature/x")]
    [InlineData("gh api -XPATCH https://api.github.com/repos/o/r --raw-field default_branch=feature/x")]
    [InlineData("gh api --method patch https://ghe.example.com/api/v3/repos/o/r -F default_branch=x")]
    public async Task DefaultBranchChange_IsRefusedAsTheUsers(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Every, reasonParts: [NamesDydoMerge, DefaultIsTheUsers]));
    }

    // ---- R34-R35: git push to the default branch, git state read offline ----

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a git push updating master, main (any case) or origin/HEAD's branch is refused as the user's, read per refspec, HEAD/@, glob, every-branch flags and upstream")]
    [Trait("Job", "contract: guard-system-enforcement.md a git push updating master, main (any case) or origin/HEAD's branch is refused as the user's, read per refspec, HEAD/@, glob, every-branch flags and upstream")]
    [InlineData(OnFeature, "git push origin HEAD:main")]
    [InlineData(OnFeature, "git push origin HEAD:master")]
    [InlineData(OnFeature, "git push origin feature:refs/heads/main")]
    [InlineData(OnFeature, "git push origin main")]
    [InlineData(OnFeature, "git push origin refs/heads/master")]
    [InlineData(OnFeature, "git push -u origin feature:Main")]
    [InlineData(OnFeature, "git push origin feature:MASTER")]
    [InlineData(OnFeature, "git push origin HEAD:refs/heads/Master")]
    [InlineData(OnFeature, "git push --force-with-lease origin HEAD:main")]
    [InlineData(OnFeature, "git push origin feature/x HEAD:main")]
    [InlineData(OnFeature, "git push origin a HEAD:main b:c")]
    [InlineData(OnFeature, "git push origin -- main")]
    [InlineData(OnFeature, "git push --tags origin main")]
    [InlineData(OnFeature, "git -C . push origin HEAD:main")]
    [InlineData(OnFeature, "git push origin refs/heads/*:refs/heads/*")]
    [InlineData(OnFeature, "git push origin 'ma*'")]
    [InlineData(OnFeature, "git push --all origin")]
    [InlineData(OnFeature, "git push --branches origin")]
    [InlineData(OriginHeadTrunk, "git push origin HEAD:trunk")]
    [InlineData(OriginHeadTrunk, "git push origin feature:refs/heads/trunk")]
    [InlineData(OnMain, "git push origin HEAD")]
    [InlineData(OnMain, "git push origin @")]
    [InlineData(OnMain, "git push -u origin HEAD")]
    [InlineData(OnMain, "git push origin")]
    [InlineData(UpstreamMain, "git push")]
    [InlineData(UpstreamMain, "git push origin")]
    [InlineData(UpstreamMain, "git push -u origin")]
    [InlineData(WorktreeOnMain, "git -C wt push origin HEAD")]
    [InlineData(WorktreeOnMain, "git -C wt push")]
    public async Task PushToTheDefaultBranch_IsRefusedAsTheUsers(string tree, string line)
    {
        await Checkout(tree);

        AssertNoMisses(await Misses(line, refused: true, Every, reasonParts: [NamesDydoMerge, DefaultIsTheUsers]));
    }

    // The twins: the same lines where git names another branch pass.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a git push updating another branch passes: git decides the current branch, its upstream and origin/HEAD")]
    [Trait("Job", "contract: guard-system-enforcement.md a git push updating another branch passes: git decides the current branch, its upstream and origin/HEAD")]
    [InlineData(OnFeature, "git push origin HEAD:trunk")]
    [InlineData(OnFeature, "git push origin HEAD")]
    [InlineData(OnFeature, "git push origin @")]
    [InlineData(OnFeature, "git push")]
    [InlineData(OnFeature, "git push origin")]
    [InlineData(OnFeature, "git push origin 'fe*'")]
    [InlineData(OnFeature, "git push origin --tags")]
    [InlineData(OnFeature, "git push --tags")]
    [InlineData(OnFeature, "git push -o ci.skip origin feature/x")]
    [InlineData(OnFeature, "git -c push.default=current push origin x:y")]
    [InlineData(OriginHeadTrunk, "git push origin HEAD")]
    [InlineData(WorktreeOnMain, "git push origin HEAD")]
    [InlineData(WorktreeOnMain, "git push")]
    [InlineData(TicketMerged, "git push")]
    [InlineData(TicketMerged, "git push origin HEAD")]
    [InlineData(TicketMerged, "git push origin DYD-1-x")]
    public async Task PushToAnotherBranch_Passes(string tree, string line)
    {
        await Checkout(tree);

        AssertNoMisses(await Misses(line, refused: false, Every));
    }

    // A Codex workdir, or the payload's cwd, is the call's directory, so its tree's HEAD is pushed.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md git state is read in the call's directory as the PR-ready check finds it")]
    [Trait("Job", "contract: guard-system-enforcement.md git state is read in the call's directory as the PR-ready check finds it")]
    [InlineData("git push origin HEAD")]
    [InlineData("git push")]
    public async Task PushOfHead_InACallDirectoryOnMain_IsRefused(string line)
    {
        await Checkout(WorktreeOnMain);

        var misses = await Misses(line, refused: true, [CodexBash, CodexPwsh, CodexArgv], workdir: Worktree, reasonParts: [DefaultIsTheUsers]);
        misses.AddRange(await Misses(line, refused: true, [ClaudeBash, ClaudePwsh], cwd: Worktree, reasonParts: [DefaultIsTheUsers]));
        AssertNoMisses(misses);
    }

    // DYD-739: a git -C tree written with a backslash, as a Windows path is. Bash drops the backslash
    // and names no tree; the tree as written is on main, so every envelope refuses.
    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a git -C tree written with a backslash names the tree as written")]
    [Trait("Job", "trap: DYD-739 a git -C tree written with a backslash names the tree as written")]
    public async Task PushOfHead_ThroughABackslashGitDashCTreeOnMain_IsRefused()
    {
        await Checkout(BackslashTreeOnMain);

        AssertNoMisses(await Misses(@"git -C w\t push origin HEAD", refused: true, Every, reasonParts: [DefaultIsTheUsers]));
    }

    // State git cannot read resolves nothing: no repository, a detached HEAD, a -C tree that does
    // not exist. A named default destination still blocks, and so does a raw merge.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md unreadable git state never blocks on its own; a named default destination blocks everywhere")]
    [Trait("Job", "contract: guard-system-enforcement.md unreadable git state never blocks on its own; a named default destination blocks everywhere")]
    [InlineData(OutsideGit, "git push", false)]
    [InlineData(OutsideGit, "git push origin", false)]
    [InlineData(OutsideGit, "git push origin HEAD", false)]
    [InlineData(Detached, "git push origin HEAD", false)]
    [InlineData(Detached, "git push", false)]
    [InlineData(OnFeature, "git -C missing push origin HEAD", false)]
    [InlineData(OutsideGit, "git push origin HEAD:main", true)]
    [InlineData(Detached, "git push origin HEAD:master", true)]
    [InlineData(OnFeature, "git -C missing push origin main", true)]
    [InlineData(OutsideGit, "gh pr merge 5", true)]
    public async Task UnreadableGitState_BlocksOnlyANamedDefault(string tree, string line, bool refused)
    {
        await Checkout(tree);

        AssertNoMisses(await Misses(line, refused, Every, reasonParts: [NamesDydoMerge]));
    }

    // ---- R36: the lines that pass ----

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md reads, help, look-alikes and ordinary pushes pass the merge-route blocks")]
    [Trait("Job", "contract: guard-system-enforcement.md reads, help, look-alikes and ordinary pushes pass the merge-route blocks")]
    [InlineData("gh pr view 5")]
    [InlineData("gh pr view 5 --json mergedAt,baseRefName")]
    [InlineData("gh pr merge --help")]
    [InlineData("gh pr merge -h")]
    [InlineData("gh pr")]
    [InlineData("gh merge pr 5")]
    [InlineData("git commit --allow-empty -m 'docs: never gh pr merge 5 or git push origin HEAD:main'")]
    [InlineData("git push origin feature/x")]
    [InlineData("git push -u origin DYD-1-x")]
    [InlineData("git push origin HEAD:feature/x")]
    [InlineData("gh api repos/o/r/pulls/5")]
    [InlineData("gh api repos/o/r/pulls/5/files")]
    [InlineData("gh api repos/o/r/pulls/5/merged")]
    [InlineData("gh api repos/o/r")]
    [InlineData("gh api graphql -f 'query=query { repository(owner: \"o\", name: \"r\") { pullRequest(number: 5) { merged } } }'")]
    [InlineData("gh repo edit --description new")]
    [InlineData("gh repo edit --help --default-branch x")]
    [InlineData("gh repo view --json defaultBranchRef")]
    [InlineData("gh api repos/o/r -f default_branch=x")]
    [InlineData("gh api -X PATCH repos/o/r -f description=x")]
    [InlineData("gh api -X PATCH repos/o/r/branches -f default_branch=x")]
    [InlineData("grep -rn 'gh pr merge' .")]
    [InlineData("grep -rn 'git push origin HEAD:main' .")]
    [InlineData("echo 'gh repo edit --default-branch x'")]
    [InlineData("gh pr comment 5 -b 'gh pr merge 5'")]
    [InlineData("echo 'git push origin x' 'git push origin HEAD:main'")]
    public async Task LookAlikeOrOrdinaryWork_Passes(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: false, Every));
    }
}
