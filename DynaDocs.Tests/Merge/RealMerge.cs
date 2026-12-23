namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Commands;
using DynaDocs.Services.Merge;
using static DynaDocs.Tests.Integration.PushedRepository;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// <see cref="MergeScenario"/> with real commits in its checkout, so <c>dydo merge</c> asks git itself what
/// the merge gives; GitHub stays the canned one, and origin is never reached. Both branches start at one
/// commit: the target, <c>feature/x</c> unless a test names another, and <c>ticket</c>, the PR's.
/// <see cref="Merge"/> runs the command line for the two branches' tips.
/// </summary>
internal sealed partial class RealMerge : IDisposable
{
    private readonly string _originalDirectory = Environment.CurrentDirectory;

    public RealMerge(string origin = "https://github.com/acme/widgets.git", string into = Target)
    {
        Into = into;
        Scenario = new MergeScenario(origin);
        try
        {
            foreach (var (name, value) in new[] { ("user.name", "Test"), ("user.email", "test@example.com"), ("commit.gpgsign", "false"), ("http.proxy", "http://127.0.0.1:9") })
                Git(Scenario.Root, "config", name, value);
            Run("symbolic-ref", "HEAD", $"refs/heads/{into}");
            Base = Commit("base", ("shared.txt", "one\ntwo\nthree\n"));
            Run("branch", "ticket");
        }
        catch
        {
            Scenario.Dispose();
            throw;
        }
    }

    public MergeScenario Scenario { get; }

    public FakeGitHub GitHub => Scenario.GitHub;

    /// <summary>The target branch.</summary>
    public string Into { get; }

    /// <summary>What the PR's body opens with, before the text every body holds.</summary>
    public string Lead { get; set; } = "";

    /// <summary>Changes what GitHub serves, after <see cref="Serve"/> and before the command runs.</summary>
    public Action? Arrange { get; set; }

    /// <summary>The commit both branches start at, which the PR's PASS names as its base.</summary>
    public string Base { get; }

    public string Tip => Run("rev-parse", $"refs/heads/{Into}");

    public string Head => Run("rev-parse", "refs/heads/ticket");

    /// <summary>The commit the PR's PASS names; the PR's head unless a test says otherwise.</summary>
    public string? Reviewed { get; set; }

    /// <summary>The base the PASS names; unless a test says otherwise the one an honest reviewer compares with: into a default branch, what the reviewed commit holds of it.</summary>
    public string? ReviewedAgainst { get; set; }

    /// <summary>The PR's branch name on GitHub.</summary>
    public string HeadRef { get; set; } = "tauntphoenix/dyd-1-frame";

    /// <summary>More verdict lines for the PR's review section, after the PASS.</summary>
    public string? Verdicts { get; set; }

    /// <summary>The tree GitHub reports for the landed merge; the one git gives unless a test says otherwise.</summary>
    public string? LandedTree { get; set; }

    public void Dispose()
    {
        Environment.CurrentDirectory = _originalDirectory;
        Scenario.Dispose();
    }

    public string BranchPath => $"{Repo}/branches/{Into}";

    public string RulesPath => $"{Repo}/rules/branches/{Into}?per_page=100&page=1";

    /// <summary>Runs git in the checkout.</summary>
    public string Run(params string[] arguments) => Git(Scenario.Root, arguments).Text.Trim();

    /// <summary>Commits the files on the current branch and returns the commit.</summary>
    public string Commit(string message, params (string Path, string Text)[] files)
    {
        foreach (var (path, text) in files)
        {
            var file = Path.Combine(Scenario.Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
        }
        Run("add", "-A");
        Run("commit", "--allow-empty", "-m", message);
        return Run("rev-parse", "HEAD");
    }

    public string CommitOn(string branch, string message, params (string Path, string Text)[] files)
    {
        Run("switch", branch);
        return Commit(message, files);
    }

    /// <summary>The target and the ticket each change a file of their own.</summary>
    public void Diverge()
    {
        CommitOn(Into, "target work", ("target.txt", "target\n"));
        CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"));
    }

    /// <summary>Merges <paramref name="other"/> into <paramref name="branch"/>; with <paramref name="hand"/>, a file is changed by hand in the merge.</summary>
    public string MergeInto(string branch, string other, string? hand = null)
    {
        Run("switch", branch);
        Run("merge", "--no-ff", "--no-commit", other);
        return hand == null ? Commit($"merge {other} into {branch}") : Commit($"merge {other} into {branch}", ("shared.txt", hand));
    }

    /// <summary>Merges <paramref name="other"/>, which conflicts in <c>shared.txt</c>, resolving it by hand to <paramref name="text"/>.</summary>
    public string ResolveInto(string branch, string other, string text)
    {
        Run("switch", branch);
        var merge = DynaDocs.Services.GitRunner.Run(Scenario.Root, "merge", "--no-ff", "--no-commit", other);
        Assert.False(merge.Ok, "the merge was meant to conflict");
        return Commit($"merge {other} into {branch}", ("shared.txt", text));
    }

    /// <summary>The tree <c>git merge</c> itself gives for the two branches, in a detached checkout.</summary>
    public string AutomaticTree()
    {
        Run("switch", "--detach", Tip);
        Run("merge", "--no-ff", "-m", "expected", Head);
        return Run("rev-parse", "HEAD^{tree}");
    }

    /// <summary>Runs <c>dydo merge</c> as typed, for the ticket's head onto the target's tip.</summary>
    public (int Exit, string Stdout, string Stderr) Merge(bool dryRun = false, string? head = null)
    {
        var tip = Tip;
        head ??= Head;
        Serve(tip, head);
        Arrange?.Invoke();
        return Dydo(tip, head, dryRun);
    }

    /// <summary>Runs <c>dydo merge</c> as typed with these pins, against whatever GitHub serves now.</summary>
    public (int Exit, string Stdout, string Stderr) Dydo(string tip, string head, bool dryRun = false)
    {
        Environment.CurrentDirectory = Scenario.Root;
        string[] arguments = ["7", "--match-head-commit", head, "--match-base-commit", tip, .. dryRun ? ["--dry-run"] : Array.Empty<string>()];
        return ConsoleCapture.All(() => MergeCommand.Create(Scenario.Sources with { Commits = root => new GitCommitGraph(root) }).Parse(arguments).Invoke());
    }

    /// <summary>Serves the open PR, reviewed and green, with the target at <paramref name="tip"/>.</summary>
    public void Serve(string tip, string head)
    {
        var against = ReviewedAgainst ?? (Into == Target ? Base : Run("merge-base", Reviewed ?? head, tip));
        string[] verdicts = [PassLine(Reviewed ?? head, reviewBase: against), .. Verdicts == null ? Array.Empty<string>() : [Verdicts]];
        var pull = Pull(Lead + Body(verdicts));
        pull["base"]!["ref"] = Into;
        pull["head"]!["sha"] = head;
        pull["head"]!["ref"] = HeadRef;
        Scenario.PullJson["body"] = pull["body"]!.DeepClone();
        var merged = pull.DeepClone();
        merged["state"] = "closed";
        merged["merged"] = true;
        GitHubReply[] open = Into == Target ? [Reply(200, pull)] : [Reply(200, pull), Reply(200, pull)];
        GitHub.On("GET", Pulls, [.. open, Reply(200, merged)]);
        GitHub.On("GET", BranchPath, Reply(200, BranchAt(tip)));
        GitHub.On("GET", RulesPath, Reply(200, "[]"));
        GitHub.On("GET", Compare(against, tip), Reply(200, """{ "status": "ahead" }"""));
        GitHub.On("GET", Compare(head, tip), Reply(200, new JsonObject { ["status"] = Contains(tip, head) ? "ahead" : "diverged" }));
        // How a landing on master is written does not hang on this answer, so there it stays unanswered.
        if (Into == Target)
            GitHub.On("GET", Compare(tip, head), Reply(200, new JsonObject { ["status"] = Contains(head, tip) ? "ahead" : "diverged" }));
        GitHub.On("GET", Suites.Replace(Sha, head), Reply(200, SuitePage(Suite("GitHub Actions", "completed", "success"))));
        GitHub.On("GET", Runs.Replace(Sha, head), Reply(200, RunPage(MergeScenario.Run("build", "completed", "success"))));
        GitHub.On("GET", Statuses.Replace(Sha, head), Reply(200, """{ "state": "pending", "total_count": 0, "statuses": [] }"""));
        GitHub.On("GET", MergeCommit, _ => Reply(200, $$"""
            { "sha": "{{MergeSha}}", "tree": { "sha": "{{LandedTree ?? AutomaticTree()}}" }, "parents": [ { "sha": "{{tip}}" }, { "sha": "{{head}}" } ] }
            """));
        GitHub.On("POST", $"{Repo}/git/commits", Reply(201, new JsonObject { ["sha"] = MergeSha }));
        GitHub.On("POST", "graphql", Reply(200, """{ "data": { "updateRefs": { "clientMutationId": null } } }"""));
    }

    /// <summary>
    /// Runs every git command a refusal prints, as printed, against an origin of its own that holds the ticket under its
    /// name on GitHub and the target; a merge that conflicts is resolved in <c>shared.txt</c> to the text.
    /// </summary>
    public void RunPrintedSteps(string refusal, string? resolution = null)
    {
        var steps = StepsRegex().Matches(refusal).Select(match => match.Groups[1].Value.Split(' ')).ToList();
        Assert.True(steps.Count > 0, refusal);
        var url = Run("remote", "get-url", "origin");
        var origin = Path.Combine(Scenario.Root, ".git", "test-origin.git");
        Run("init", "--bare", "--quiet", origin);
        Run("remote", "set-url", "origin", origin);
        Run("push", "--quiet", "--force", "origin", $"ticket:refs/heads/{HeadRef}", Into);
        foreach (var step in steps)
        {
            if (DynaDocs.Services.GitRunner.Run(Scenario.Root, step) is not { Ok: false } stopped)
                continue;
            Assert.True(step[0] == "merge" && resolution != null, $"git {string.Join(' ', step)}: {stopped.Text}{stopped.Error}\nof\n{refusal}");
            Commit("resolve", ("shared.txt", resolution!));
        }
        Run("fetch", "--quiet", "origin");
        Run("remote", "set-url", "origin", url);
    }

    [GeneratedRegex("^  git (.+?)\r?$", RegexOptions.Multiline)]
    private static partial Regex StepsRegex();

    private bool Contains(string commit, string ancestor) =>
        DynaDocs.Services.GitRunner.Run(Scenario.Root, "merge-base", "--is-ancestor", ancestor, commit).Ok;
}
