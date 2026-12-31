namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Commands;
using DynaDocs.Services.Merge;
using static DynaDocs.Tests.Integration.PushedRepository;
using static FakeGitHub;
using static MergeScenario;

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

    public string Into { get; }

    public string Lead { get; set; } = "";

    public Action? Arrange { get; set; }

    public string Base { get; }

    public string Tip => Run("rev-parse", $"refs/heads/{Into}");

    public string Head => Run("rev-parse", "refs/heads/ticket");

    public string? Reviewed { get; set; }

    public string? ReviewedAgainst { get; set; }

    public string HeadRef { get; set; } = "tauntphoenix/dyd-1-frame";

    public string? Verdicts { get; set; }

    public string? LandedTree { get; set; }

    public void Dispose()
    {
        Environment.CurrentDirectory = _originalDirectory;
        Scenario.Dispose();
    }

    public string BranchPath => $"{Repo}/branches/{Into}";

    public string RulesPath => $"{Repo}/rules/branches/{Into}?per_page=100&page=1";

    public string Run(params string[] arguments) => Git(Scenario.Root, arguments).Text.Trim();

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

    public void Diverge()
    {
        CommitOn(Into, "target work", ("target.txt", "target\n"));
        CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"));
    }

    public string MergeInto(string branch, string other, string? hand = null)
    {
        Run("switch", branch);
        Run("merge", "--no-ff", "--no-commit", other);
        return hand == null ? Commit($"merge {other} into {branch}") : Commit($"merge {other} into {branch}", ("shared.txt", hand));
    }

    public string ResolveInto(string branch, string other, string text)
    {
        Run("switch", branch);
        var merge = DynaDocs.Services.GitRunner.Run(Scenario.Root, "merge", "--no-ff", "--no-commit", other);
        Assert.False(merge.Ok, "the merge was meant to conflict");
        return Commit($"merge {other} into {branch}", ("shared.txt", text));
    }

    public string AutomaticTree()
    {
        Run("switch", "--detach", Tip);
        Run("merge", "--no-ff", "-m", "expected", Head);
        return Run("rev-parse", "HEAD^{tree}");
    }

    public (int Exit, string Stdout, string Stderr) Merge(bool dryRun = false, string? head = null)
    {
        var tip = Tip;
        head ??= Head;
        Serve(tip, head);
        Arrange?.Invoke();
        return Dydo(tip, head, dryRun);
    }

    public (int Exit, string Stdout, string Stderr) Dydo(string tip, string head, bool dryRun = false)
    {
        Environment.CurrentDirectory = Scenario.Root;
        string[] arguments = ["7", "--match-head-commit", head, "--match-base-commit", tip, .. dryRun ? ["--dry-run"] : Array.Empty<string>()];
        return Scenario.Capture(() => MergeCommand.Create(Scenario.Sources with { Commits = root => new GitCommitGraph(root) }).Parse(arguments).Invoke());
    }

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
