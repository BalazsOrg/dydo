namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The merge-route hard blocks (dydo/understand/guard-system-enforcement.md, Merge-route blocks;
/// DR 061 decisions 6-8): a raw PR merge, a default-branch change and a git push to the default
/// branch are refused for every caller, top-level or sub-agent, under Claude's Bash and PowerShell
/// tools and Codex's argv arrays, naming dydo merge. Each row drives the hook in its own pushed
/// checkout, its origin a bare repository in the case's scratch folder, and runs the line under
/// every envelope it names, top-level and as a sub-agent, so one row reports all its misses.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesMergeTests : GuardHookCaseBase, IAsyncLifetime
{
    private const string NamesDydoMerge = "dydo merge";
    private const string DefaultIsTheUsers = "the default branch is the user's";
    private const string Worker = "wkr-routes-l5";

    // Claude's two tools as its installed hook calls the guard, then Codex's bash and pwsh envelopes and its bare argv.
    private const string ClaudeBash = "claude-bash";
    private const string ClaudePwsh = "claude-powershell";
    private const string CodexBash = "codex-bash";
    private const string CodexPwsh = "codex-pwsh";
    private const string CodexArgv = "codex-argv";

    private static readonly string[] Every = [ClaudeBash, ClaudePwsh, CodexBash, CodexPwsh, CodexArgv];
    private static readonly string[] Pwsh = [ClaudePwsh, CodexPwsh];

    // The checkout a row runs in. Each is a fresh pushed repository on `feature`, then:
    private const string OnFeature = "on feature";                     // unchanged: upstream origin/feature
    private const string UpstreamMain = "work, upstream main";         // on work, its upstream origin/main
    private const string OnMain = "on main";                           // on main, no upstream
    private const string OriginHeadTrunk = "origin/HEAD is trunk";     // on feature; origin/HEAD names trunk
    private const string WorktreeOnMain = "wt on main";                // a linked worktree wt on main
    private const string BackslashTreeOnMain = @"w\t on main";         // a linked worktree written w\t, on main
    private const string Detached = "detached";                        // HEAD detached: no current branch
    private const string TicketMerged = "ticket merged its feature";   // DYD-1-x, upstream origin/DYD-1-x, feature/f merged in
    private const string OutsideGit = "outside git";                   // no repository, no git above it

    private string? _ceiling;

    private string Worktree => Path.Combine(TestDir, "wt");

    // ---- R30-R32: raw merges ----

    [Theory]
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
    [Trait("Job", "contract: guard-system-enforcement.md gh pr merge is refused into any base, with --auto, -R/--repo before pr, gh under any path, case or .exe")]
    public async Task GhPrMerge_UnderAWindowsPath_IsRefusedInPowerShell()
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(@"C:\Tools\GH.EXE pr merge 5", refused: true, Pwsh, reasonParts: [NamesDydoMerge]));
    }

    [Theory]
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
    [Trait("Job", "trap: DYD-739 a git -C tree written with a backslash names the tree as written")]
    public async Task PushOfHead_ThroughABackslashGitDashCTreeOnMain_IsRefused()
    {
        await Checkout(BackslashTreeOnMain);

        AssertNoMisses(await Misses(@"git -C w\t push origin HEAD", refused: true, Every, reasonParts: [DefaultIsTheUsers]));
    }

    // State git cannot read resolves nothing: no repository, a detached HEAD, a -C tree that does
    // not exist. A named default destination still blocks, and so does a raw merge.
    [Theory]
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

    // Data a shell only reads: a comment, a heredoc body, a quoted mention. On a branch whose
    // upstream is main, so a bare push read out of a continuation would be refused.
    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md a comment, heredoc body or quoted mention of a route passes")]
    [InlineData("# gh pr merge 5")]
    [InlineData("cat <<'EOF' > notes.txt\ngh pr merge 5 --auto\ngit push origin HEAD:main\nEOF")]
    [InlineData("git commit -m \"Document \\\"git fetch && gh pr merge 12\\\" usage\"")]
    [InlineData("git commit -m \"don't \\\"x; gh repo edit --default-branch y\\\"\"")]
    [InlineData("printf \"example: \\\"; gh pr merge 5; \\\"\\n\"")]
    [InlineData("git push \\\n  -u origin work")]
    [InlineData("echo \\\ngh pr merge 5")]
    public async Task BashData_Passes(string line)
    {
        await Checkout(UpstreamMain);

        // An unmarked Bash call on Windows is read both ways; Claude's hook marks its host, so both bash lanes are bash's alone.
        AssertNoMisses(await Misses(line, refused: false, [ClaudeBash, CodexBash]));
    }

    // A route that runs: after a separator, on its own line, in a substitution, inside double quotes too.
    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md the line is read as the PR-ready check reads it: command position and substitutions")]
    [InlineData("git status && gh pr merge 5")]
    [InlineData("git status\ngh pr merge 5")]
    [InlineData("echo \"$(gh pr merge 5)\"")]
    [InlineData("echo `gh pr merge 5`")]
    [InlineData("echo hi; git push origin HEAD:main")]
    public async Task BashRouteThatRuns_IsRefused(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, [ClaudeBash, CodexBash], reasonParts: [NamesDydoMerge]));
    }

    // PowerShell's own separators and quotes: a CR, a curly quote, a caret is no escape, a backtick continuation.
    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md the line is read in PowerShell as the PR-ready check reads it")]
    [InlineData("& gh.exe api graphql -f query='x'; git push origin `\n  HEAD:main")]
    [InlineData("echo 'x'\rgh pr merge 5")]
    [InlineData("echo x # note\rgh pr merge 5")]
    [InlineData("echo ‘a'; gh pr merge 5; ’b'")]
    [InlineData("echo \"a”; gh pr merge 5; “b\"")]
    [InlineData("echo a^;gh pr merge 5")]
    [InlineData("echo 'x'\rgit push origin main")]
    [InlineData("echo ‘a'; git push origin main; ’b'")]
    [InlineData("echo a^;git push origin main")]
    public async Task PowerShellRouteThatRuns_IsRefused(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Pwsh, reasonParts: [NamesDydoMerge]));
    }

    [Fact]
    [Trait("Job", "contract: guard-system-enforcement.md dydo merge passes in the worker lane")]
    public async Task DydoMerge_Passes_InTheWorkerLaneToo()
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses("dydo merge 5 --match-head-commit 0123456789abcdef0123456789abcdef01234567", refused: false, Every));
    }

    // ---- R37: wrappers and Codex argv ----

    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md a wrapper's command string is read and refused for the route it holds")]
    [InlineData(OnFeature, "bash -c 'gh pr merge 5'")]
    [InlineData(OnFeature, "sh -c 'git status; git push origin HEAD:main'")]
    [InlineData(OnFeature, "eval 'gh pr merge 5 --auto'")]
    [InlineData(OnFeature, "pwsh -NoProfile -Command 'git push origin HEAD:master'")]
    [InlineData(OnFeature, "cmd /c gh pr merge 5")]
    [InlineData(OnFeature, "env -S 'gh pr merge 5'")]
    [InlineData(OnFeature, "env GH_REPO=o/r gh pr merge 5")]
    [InlineData(OnFeature, "sudo -u me git push origin HEAD:main")]
    [InlineData(OnFeature, "ssh host 'gh repo edit --default-branch x'")]
    [InlineData(OnFeature, "watch gh pr merge 5")]
    [InlineData(OnFeature, "timeout 10 gh pr merge 5")]
    [InlineData(OnFeature, "nohup gh pr merge 5")]
    [InlineData(UpstreamMain, "bash -c 'git push'")]
    public async Task WrappedRoute_IsReadAndRefused(string tree, string line)
    {
        await Checkout(tree);

        AssertNoMisses(await Misses(line, refused: true, [ClaudeBash, CodexBash, CodexArgv], reasonParts: [NamesDydoMerge]));
    }

    // ---- R39: the order ----

    // A force push to main is the dangerous pattern's refusal: the merge-route blocks run after it.
    [Fact]
    [Trait("Job", "contract: guard-system-enforcement.md the merge-route blocks run right after the dangerous patterns")]
    public async Task ForcePushToMain_IsTheDangerousPatternsRefusal()
    {
        await Checkout(OnFeature);

        foreach (var agent in new[] { null, Worker })
        {
            var reason = (await GuardWithStdinAsync(Payload(ClaudeBash, "git push --force origin main", agent), "--host", ClaudeGuardWiring.Host))
                .AssertPreToolUseDenied();
            Assert.True(reason.Contains("Dangerous command pattern") && !reason.Contains(NamesDydoMerge), $"{agent ?? "top-level"}: {reason}");
        }
    }

    // DYD-386: before every nudge. A block nudge on the same words is not the refusal, and a warn
    // nudge matching everything is never armed, so the refusal repeats on every try.
    [Theory]
    [Trait("Job", "trap: DYD-386 a merge-route refusal runs before every nudge and never arms a warn")]
    [InlineData("block", null)]
    [InlineData("block", Worker)]
    [InlineData("warn", null)]
    [InlineData("warn", Worker)]
    public async Task MergeRoute_WithAMatchingNudge_RefusesEveryTryAndArmsNoWarn(string severity, string? agent)
    {
        await Checkout(OnFeature);
        const string line = "gh pr merge 5";
        AddNudges(("gh pr merge", "L5 nudge.", severity, null));
        var marker = Path.Combine(GuardCommand.GuardEnv.Load(TestDir).MarkerDir, GuardCommand.CommandWarnMarkerName("gh pr merge", line));

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var reason = (await GuardWithStdinAsync(Payload(ClaudeBash, line, agent), "--host", ClaudeGuardWiring.Host)).AssertPreToolUseDenied();

            Assert.True(reason.Contains(NamesDydoMerge) && !reason.Contains("L5 nudge."), $"try {attempt}: {reason}");
            Assert.False(File.Exists(marker), $"try {attempt} armed the warn marker");
        }
    }

    // ---- R40: B60, both halves (DYD-665) ----

    // Inside a word, pwsh keeps a backtick-escaped CR and ends the statement at the LF after it, so
    // the route on the next line runs.
    [Theory]
    [Trait("Job", "trap: DYD-665 a backtick before CRLF inside a word ends the PowerShell statement, so the next line's route runs")]
    [InlineData("x`\r\ngh pr merge 5")]
    [InlineData("x`\r\ngit push origin main")]
    public async Task BacktickCrlfInsideAWord_BeforeARoute_IsRefusedInPowerShell(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: true, Pwsh, reasonParts: [NamesDydoMerge]));
    }

    // Its twin: between words, or after a quoted argument, the backtick continues the line, so pwsh
    // runs one echo whose arguments spell the route.
    [Theory]
    [Trait("Job", "trap: DYD-665 a backtick before CRLF between words or after a quoted argument continues the line, so the route is an argument")]
    [InlineData("echo x `\r\ngit push origin main")]
    [InlineData("echo 'x'`\r\ngh pr merge 5")]
    [InlineData("echo \"x\"`\r\ngh pr merge 5")]
    public async Task BacktickCrlfBetweenWords_BeforeARoute_PassesInPowerShell(string line)
    {
        await Checkout(OnFeature);

        AssertNoMisses(await Misses(line, refused: false, Pwsh));
    }

    // ---- Fixture ----

    public new Task DisposeAsync()
    {
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", _ceiling);
        return base.DisposeAsync();
    }

    /// <summary>
    /// A fresh dydo project made the named checkout, pushed to a bare origin in the case's scratch
    /// folder. Outside git, git may not look above the project, so a checkout around the temp folder
    /// decides nothing; the ceiling is restored when the case ends.
    /// </summary>
    private async Task Checkout(string tree)
    {
        await InitProjectAsync("none");
        if (tree == OutsideGit)
        {
            _ceiling = Environment.GetEnvironmentVariable("GIT_CEILING_DIRECTORIES");
            Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", Path.GetDirectoryName(TestDir));
            Assert.False(GitRunner.Run(TestDir, "rev-parse", "--git-dir").Ok, "git found a repository around the project");
            return;
        }

        Create(TestDir, Path.Combine(HostScratch, "origin.git"));
        switch (tree)
        {
            case UpstreamMain:
                Git(TestDir, "push", "origin", "feature:main");
                Git(TestDir, "checkout", "-b", "work");
                Git(TestDir, "branch", "-u", "origin/main");
                break;
            case OnMain:
                Git(TestDir, "checkout", "-b", "main");
                break;
            case OriginHeadTrunk:
                Git(TestDir, "push", "origin", "feature:trunk");
                Git(TestDir, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/trunk");
                break;
            case WorktreeOnMain:
                Git(TestDir, "worktree", "add", "-b", "main", Worktree);
                break;
            case BackslashTreeOnMain:
                Git(TestDir, "worktree", "add", "-b", "main", Path.Combine(TestDir, @"w\t"));
                break;
            case Detached:
                Git(TestDir, "checkout", "--detach");
                break;
            case TicketMerged:
                Git(TestDir, "branch", "-m", "feature", "feature/f");
                Git(TestDir, "push", "origin", "--delete", "feature");
                Git(TestDir, "push", "-u", "origin", "feature/f");
                Git(TestDir, "checkout", "-b", "DYD-1-x");
                WriteFile("ticket.md", "ticket\n");
                Commit(TestDir, "ticket work");
                Git(TestDir, "push", "-u", "origin", "DYD-1-x");
                Git(TestDir, "checkout", "feature/f");
                WriteFile("base.md", "moved on\n");
                Commit(TestDir, "feature moved");
                Git(TestDir, "push", "origin", "feature/f");
                Git(TestDir, "checkout", "DYD-1-x");
                Git(TestDir, "merge", "--no-ff", "-m", "Merge feature/f", "origin/feature/f");
                Assert.Equal(2, GitRunner.Run(TestDir, "rev-list", "--parents", "-n1", "HEAD").Text.Trim().Split(' ').Length - 1);
                break;
        }
    }

    /// <summary>
    /// The decision under each envelope, top-level and as a sub-agent, that is not the expected one.
    /// A refusal must carry every reason part.
    /// </summary>
    private async Task<List<string>> Misses(string line, bool refused, IEnumerable<string> envelopes,
        string? workdir = null, string? cwd = null, params string[] reasonParts)
    {
        List<string> misses = [];
        foreach (var envelope in envelopes)
        foreach (var agent in new[] { null, Worker })
        {
            var args = envelope.StartsWith("claude", StringComparison.Ordinal) ? new[] { "--host", ClaudeGuardWiring.Host } : [];
            var result = await GuardWithStdinAsync(Payload(envelope, line, agent, workdir, cwd), args);
            var denied = !result.IsPreToolUseAllowed;
            var reason = denied ? result.AssertPreToolUseDenied() : "";
            if (denied != refused || (denied && reasonParts.Any(part => !reason.Contains(part))))
                misses.Add($"{envelope} {agent ?? "top-level"} {(denied ? "denied" : "allowed")}: {line}\n    {reason.Replace("\n", "\n    ")}");
        }
        return misses;
    }

    private string Payload(string envelope, string line, string? agent, string? workdir = null, string? cwd = null)
    {
        object command = envelope switch
        {
            CodexBash => new[] { "bash", "-lc", line },
            CodexPwsh => new[] { "pwsh", "-Command", line },
            CodexArgv => Words(line),
            _ => line,
        };
        var toolInput = new Dictionary<string, object?> { ["command"] = command };
        if (workdir != null) toolInput["workdir"] = workdir;
        var payload = new Dictionary<string, object?>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = envelope == ClaudePwsh ? "PowerShell" : "Bash",
            ["tool_input"] = toolInput,
            ["cwd"] = cwd ?? TestDir,
        };
        if (!envelope.StartsWith("claude", StringComparison.Ordinal)) payload["turn_id"] = "turn-1";
        if (agent != null)
        {
            payload["agent_id"] = agent;
            payload["agent_type"] = "code-writer";
        }
        return JsonSerializer.Serialize(payload);
    }

    // A bare argv array of the line's words: split at spaces, a single-quoted run one word, its quotes dropped.
    private static string[] Words(string line)
    {
        List<string> words = [];
        var word = new System.Text.StringBuilder();
        var quoted = false;
        var any = false;
        foreach (var c in line)
        {
            if (c == '\'')
            {
                quoted = !quoted;
                any = true;
            }
            else if (c == ' ' && !quoted)
            {
                if (any) words.Add(word.ToString());
                word.Clear();
                any = false;
            }
            else
            {
                word.Append(c);
                any = true;
            }
        }
        if (any) words.Add(word.ToString());
        return [.. words];
    }

    private static void AssertNoMisses(List<string> misses) =>
        Assert.True(misses.Count == 0, $"{misses.Count} misses:\n{string.Join("\n", misses)}");
}
