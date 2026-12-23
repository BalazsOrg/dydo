namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using System.Text.RegularExpressions;
using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The PR-ready check's tree, repository and refusal at the hook (dydo/understand/guard-system-enforcement.md,
/// Also Enforced, the PR-ready check; behaviours R10-R16 of dydo/project/reviews/dyd-1741-guard-routes-rebuild.md).
/// Every row builds its own checkout in its project: committed on <c>feature</c> and pushed to a local
/// bare remote, whose fetch URL then names <c>github.com/Acme/LC</c> while pushes still go to the bare
/// one. The upstream is the local remote-tracking ref, so nothing reaches the network.
/// </summary>
[Collection("Integration")]
public sealed partial class GuardRoutesPrTreeTests : GuardHookCaseBase
{
    public enum Lane
    {
        /// <summary>Claude Code's Bash tool, top level.</summary>
        Bash,
        /// <summary>The same call from a sub-agent: the worker lane.</summary>
        Worker,
        /// <summary>Claude Code's PowerShell tool.</summary>
        PowerShell,
        /// <summary>A Codex shell call in its envelope, <c>["bash", "-lc", script]</c>.</summary>
        CodexEnvelope,
        /// <summary>A Codex bare argv array, the command's words.</summary>
        CodexArgv,
    }

    private const string Origin = "https://github.com/Acme/LC.git";
    private const string Reviewed = "--body '## Independent review'";

    // Fragments the spec gives the refusals: the tree one asks for dydo pr-ready, the foreign one
    // says to run the call from that repository's checkout.
    private const string AsksForPrReady = "dydo pr-ready";
    private const string FromThatCheckout = "that repo's checkout";

    private string Wt => Path.Combine(TestDir, "wt");

    private string Tree(string name) => name switch
    {
        "main" => TestDir,
        "src" => Path.Combine(TestDir, "src"),
        _ => Path.Combine(TestDir, name),
    };

    // ---- Fixture ----

    /// <summary>
    /// dydo init, then the project committed on feature and pushed to origin.git beside it. The
    /// folders other rows add are ignored up front, so they never count as untracked.
    /// </summary>
    private async Task Checkout(string origin = Origin)
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"),
            "\n/origin.git/\n/wt/\n/wt2/\n/WT/\n/nested/\n/nested-origin.git/\n/clone/\n");
        var bare = Path.Combine(TestDir, "origin.git");
        Create(TestDir, bare);
        Directory.CreateDirectory(Path.Combine(TestDir, "src"));
        File.WriteAllText(Path.Combine(TestDir, "src", "app.txt"), "app\n");
        Commit(TestDir, "src");
        Git(TestDir, "push", "-q", "origin", "feature");
        if (origin.Length == 0) return;
        Git(TestDir, "remote", "set-url", "origin", origin);
        Git(TestDir, "remote", "set-url", "--push", "origin", bare);
    }

    /// <summary>A linked worktree at <paramref name="name"/> on a new branch, pushed with -u.</summary>
    private void Worktree(string name = "wt", string branch = "topic")
    {
        Git(TestDir, "worktree", "add", "-q", "-b", branch, Tree(name));
        Git(Tree(name), "push", "-q", "-u", "origin", branch);
    }

    private void Dirty(string tree = "main") => File.WriteAllText(Path.Combine(Tree(tree), "wip.txt"), "w\n");

    // ---- Calls ----

    private static string Payload(Lane lane, string command, string? cwd, string? toolCwd = null,
        string? workdir = null, bool codex = false)
    {
        object commandValue = lane switch
        {
            Lane.CodexEnvelope => new[] { "bash", "-lc", command },
            Lane.CodexArgv => command.Split(' '),
            _ => command,
        };
        var toolInput = new Dictionary<string, object?> { ["command"] = commandValue };
        if (toolCwd != null) toolInput["cwd"] = toolCwd;
        if (workdir != null) toolInput["workdir"] = workdir;
        var payload = new Dictionary<string, object?>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = lane switch
            {
                Lane.PowerShell => "PowerShell",
                Lane.CodexEnvelope or Lane.CodexArgv => "exec",
                _ => "Bash",
            },
            ["tool_input"] = toolInput,
        };
        if (lane == Lane.Worker) payload["agent_id"] = "agent-1";
        if (cwd != null) payload["cwd"] = cwd;
        if (codex || lane is Lane.CodexEnvelope or Lane.CodexArgv) payload["turn_id"] = "turn-1";
        return JsonSerializer.Serialize(payload);
    }

    private Task<CommandResult> Call(string command, Lane lane = Lane.Bash) =>
        GuardWithStdinAsync(Payload(lane, command, TestDir));

    /// <summary>The trees a refusal lists on its Checked lines, each with whether it is marked clean.</summary>
    private static Dictionary<string, bool> CheckedTrees(string stderr) =>
        CheckedLine().Matches(stderr).ToDictionary(m => m.Groups["tree"].Value, m => m.Groups["note"].Value.Contains("clean"));

    [GeneratedRegex(@"^\s*Checked: (?<tree>.+?)(?: \((?<note>[^()]*)\))?\r?$", RegexOptions.Multiline)]
    private static partial Regex CheckedLine();

    private static void AssertTreeRefusal(CommandResult result, string tree, string label)
    {
        Assert.True(Decision(result) == "deny", $"{label}: expected a refusal\n{result.Stderr}");
        Assert.Contains(AsksForPrReady, result.Stderr);
        Assert.True(CheckedTrees(result.Stderr).ContainsKey(tree), $"{label}: the refusal should name {tree}\n{result.Stderr}");
    }

    // ---- R10: the tree states ----

    public static TheoryData<string, Lane> TreeStates()
    {
        var data = new TheoryData<string, Lane>();
        foreach (var state in new[] { "clean", "remote moved, tracking ref not", "untracked", "unstaged", "staged", "ahead", "behind", "no upstream" })
            foreach (var lane in new[] { Lane.Bash, Lane.Worker })
                data.Add(state, lane);
        foreach (var state in new[] { "clean", "untracked" })
            foreach (var lane in new[] { Lane.PowerShell, Lane.CodexEnvelope, Lane.CodexArgv })
                data.Add(state, lane);
        return data;
    }

    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md a PR call is refused while its tree has staged, unstaged or untracked files, or HEAD has no upstream or differs from the local remote-tracking ref; nothing is fetched")]
    [MemberData(nameof(TreeStates))]
    public async Task TreeState_DecidesAPrCall(string state, Lane lane)
    {
        // The fetch row keeps origin's URL on the bare remote, so a fetch would reach it.
        await Checkout(state == "remote moved, tracking ref not" ? "" : Origin);
        string? names = null;
        switch (state)
        {
            case "remote moved, tracking ref not":
                var clone = Path.Combine(TestDir, "clone");
                Git(TestDir, "clone", "-q", "-b", "feature", Path.Combine(TestDir, "origin.git"), clone);
                Git(clone, "config", "user.name", "Test");
                Git(clone, "config", "user.email", "test@example.com");
                Git(clone, "config", "commit.gpgsign", "false");
                File.WriteAllText(Path.Combine(clone, "later.txt"), "l\n");
                Commit(clone, "later");
                Git(clone, "push", "-q", "origin", "feature");
                break;
            case "untracked": Dirty(); names = @"untracked.*wip\.txt"; break;
            case "unstaged": File.AppendAllText(Path.Combine(TestDir, "readme.md"), "more\n"); names = @"unstaged.*readme\.md"; break;
            case "staged": Dirty(); Git(TestDir, "add", "wip.txt"); names = @"(?<!un)staged.*wip\.txt"; break;
            case "ahead": Dirty(); Commit(TestDir, "ahead"); names = "upstream"; break;
            case "behind":
                Dirty();
                Commit(TestDir, "pushed then dropped");
                Git(TestDir, "push", "-q", "origin", "feature");
                Git(TestDir, "reset", "-q", "--hard", "HEAD~1");
                names = "upstream";
                break;
            case "no upstream": Git(TestDir, "checkout", "-q", "-b", "local-only"); names = "no upstream"; break;
        }

        var result = await Call("gh pr ready 12", lane);

        if (names == null)
        {
            Assert.True(result.IsPreToolUseAllowed, $"{state} {lane}: expected an allow\n{result.Stderr}");
            return;
        }
        AssertTreeRefusal(result, TestDir, $"{state} {lane}");
        Assert.Matches(names, result.Stderr);
    }

    // ---- R11: which directory is the call's tree ----

    // main is dirty, wt a clean pushed worktree, src a folder of main. The process runs in nested, a
    // clean checkout of its own inside the project, so a call read against the process directory
    // instead of the project root would pass.
    public static TheoryData<string, string?> CallDirectories => new()
    {
        { "payload cwd", "main" },
        { "clean payload cwd", null },
        { "tool cwd over payload cwd", null },
        { "dirty tool cwd over clean payload cwd", "main" },
        { "tool cwd over workdir", "main" },
        { "clean tool cwd over dirty workdir", null },
        { "workdir over payload cwd", null },
        { "dirty workdir over clean payload cwd", "main" },
        { "relative workdir under payload cwd", "src" },
        { "relative tool cwd under payload cwd", "src" },
        { "payload cwd in a subdirectory", "src" },
        { "no cwd", "root" },
        { "codex without cwd", "root" },
        { "blank cwd", "root" },
        { "blank tool cwd and workdir", "main" },
    };

    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md the tree is the call's directory: the tool input's cwd, else Codex's workdir (relative under the payload's cwd), else the payload's cwd, else the project root, and the refusal says which; trap: DYD-391 the check read the project root instead of the call's own tree")]
    [MemberData(nameof(CallDirectories))]
    public async Task CallDirectory_IsTheTreeChecked(string form, string? refusedIn)
    {
        await Checkout();
        Worktree();
        Dirty();
        var nested = Path.Combine(TestDir, "nested");
        Create(nested, Path.Combine(TestDir, "nested-origin.git"));
        Environment.CurrentDirectory = nested;
        const string command = "gh pr ready 12";
        var (main, wt) = (TestDir, Wt);
        var payload = form switch
        {
            "payload cwd" => Payload(Lane.Bash, command, main),
            "clean payload cwd" => Payload(Lane.Bash, command, wt),
            "tool cwd over payload cwd" => Payload(Lane.Bash, command, main, toolCwd: wt),
            "dirty tool cwd over clean payload cwd" => Payload(Lane.Bash, command, wt, toolCwd: main),
            "tool cwd over workdir" => Payload(Lane.Bash, command, wt, toolCwd: main, workdir: wt, codex: true),
            "clean tool cwd over dirty workdir" => Payload(Lane.Bash, command, main, toolCwd: wt, workdir: main, codex: true),
            "workdir over payload cwd" => Payload(Lane.Bash, command, main, workdir: wt, codex: true),
            "dirty workdir over clean payload cwd" => Payload(Lane.Bash, command, wt, workdir: main, codex: true),
            "relative workdir under payload cwd" => Payload(Lane.Bash, command, main, workdir: "src", codex: true),
            "relative tool cwd under payload cwd" => Payload(Lane.Bash, command, main, toolCwd: "src"),
            "payload cwd in a subdirectory" => Payload(Lane.Bash, command, Tree("src")),
            "no cwd" => Payload(Lane.Bash, command, null),
            "codex without cwd" => Payload(Lane.Bash, command, null, codex: true),
            "blank cwd" => Payload(Lane.Bash, command, "  "),
            _ => Payload(Lane.Bash, command, main, toolCwd: "  ", workdir: "", codex: true),
        };

        var result = await GuardWithStdinAsync(payload);

        if (refusedIn == null)
        {
            Assert.True(result.IsPreToolUseAllowed, $"{form}: expected an allow\n{result.Stderr}");
            return;
        }
        AssertTreeRefusal(result, refusedIn == "root" ? main : Tree(refusedIn), form);
        Assert.Equal(refusedIn == "root", result.Stderr.Contains("project root"));
    }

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
