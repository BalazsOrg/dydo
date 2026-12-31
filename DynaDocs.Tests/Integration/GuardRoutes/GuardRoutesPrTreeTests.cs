namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text.Json;
using System.Text.RegularExpressions;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md a PR call is refused while its tree has staged, unstaged or untracked files, or HEAD has no upstream or differs from the local remote-tracking ref; nothing is fetched")]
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
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-enforcement.md the tree is the call's directory: the tool input's cwd, else Codex's workdir (relative under the payload's cwd), else the payload's cwd, else the project root, and the refusal says which; trap: the check read the project root instead of the call's own tree")]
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
}
