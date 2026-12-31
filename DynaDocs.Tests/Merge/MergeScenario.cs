namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using DynaDocs.Tests.Integration.GuardHook;
using static DynaDocs.Tests.Integration.PushedRepository;
using static FakeGitHub;

internal sealed class MergeScenario : IDisposable
{
    public const string Sha = "0123456789abcdef0123456789abcdef01234567";
    public const string Tip = "1111111111111111111111111111111111111111";
    public const string ReviewBase = "2222222222222222222222222222222222222222";
    public const string MergeSha = "3333333333333333333333333333333333333333";
    public const string Tree = "4444444444444444444444444444444444444444";
    public const string Stale = "6666666666666666666666666666666666666666";
    public const string Moved = "7777777777777777777777777777777777777777";
    public const string Repo = "repos/acme/widgets";
    public const string RepositoryId = "R_kgDOAcmeWidgets";
    public const string Target = "feature/x";
    public const int Number = 7;

    public const string Pulls = Repo + "/pulls/7";
    public const string Branch = Repo + "/branches/feature/x";
    public const string Rules = Repo + "/rules/branches/feature/x?per_page=100&page=1";
    public const string Suites = Repo + "/commits/" + Sha + "/check-suites?per_page=100&page=1";
    public const string Runs = Repo + "/commits/" + Sha + "/check-runs?filter=latest&per_page=100&page=1";
    public const string Statuses = Repo + "/commits/" + Sha + "/status?per_page=100&page=1";
    public const string Merges = Repo + "/merges";
    public const string MergeCommit = Repo + "/git/commits/" + MergeSha;

    private readonly HostIsolation _host;
    private readonly Dictionary<string, string?> _saved = [];

    public MergeScenario(string origin = "https://github.com/acme/widgets.git")
    {
        _host = new HostIsolation(FixtureRoot.Path);
        Root = FixtureRoot.CreateFolder(_host.Scratch, "checkout-");
        foreach (var (name, value) in _host.Variables)
        {
            _saved[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
        try
        {
            Git(Root, "init", "-b", "master");
            File.WriteAllText(Path.Combine(Root, "dydo.json"), "{}\n");
            Git(Root, "remote", "add", "origin", origin);
        }
        catch
        {
            Dispose();
            throw;
        }

        PullJson = Pull(Body(PassLine()));
        Reviews = new FakeReviews(() => PullJson["body"]!.GetValue<string>());
        GitHub.On("GET", Pulls, Reply(200, PullJson), Reply(200, MergedPull()));
        GitHub.On("GET", Repo, Reply(200, $$"""{ "full_name": "acme/widgets", "default_branch": "master", "node_id": "{{RepositoryId}}" }"""));
        GitHub.On("GET", Branch, Reply(200, BranchJson));
        GitHub.On("GET", Rules, Reply(200, "[]"));
        GitHub.On("GET", Compare(ReviewBase, Tip), Reply(200, """{ "status": "ahead" }"""));
        GitHub.On("GET", Compare(Tip, Sha), Reply(200, """{ "status": "diverged" }"""));
        foreach (var tip in new[] { Tip, Stale, Moved })
            GitHub.On("GET", Compare(Sha, tip), Reply(200, """{ "status": "diverged" }"""));
        GitHub.On("GET", Suites, Reply(200, SuitePage(Suite("GitHub Actions", "completed", "success"))));
        GitHub.On("GET", Runs, Reply(200, RunPage(Run("build", "completed", "success"))));
        GitHub.On("GET", Statuses, Reply(200, """{ "state": "pending", "total_count": 0, "statuses": [] }"""));
        GitHub.On("POST", Merges, Reply(201, $$"""{ "sha": "{{MergeSha}}" }"""));
        GitHub.On("GET", MergeCommit, Reply(200, MergeCommitJson(Tip)));
    }

    public string Root { get; }

    public FakeGitHub GitHub { get; } = new();

    public FakeCommits Commits { get; } = new();

    public FakeReviews Reviews { get; }

    public JsonObject PullJson { get; }

    public JsonObject BranchJson { get; } = BranchAt(Tip);

    public MergeSources Sources => new(host =>
    {
        Host = host;
        return GitHub;
    })
    {
        Commits = _ => Commits,
        Reviews = Reviews.Tickets,
        Dytest = (_, arguments) =>
        {
            DytestCalls.Add(arguments);
            return Dytest(arguments);
        },
        Wait = Waits.Add
    };

    public Func<IReadOnlyList<string>, DytestReply?> Dytest { get; set; } = _ => null;

    public List<IReadOnlyList<string>> DytestCalls { get; } = [];

    public string? DytestNote { get; private set; }

    public (int Exit, string Stdout, string Stderr) Capture(Func<int> command)
    {
        var (exit, stdout, stderr) = ConsoleCapture.All(command);
        DytestNote = stdout.Split('\n').SingleOrDefault(line => line.StartsWith("note: not covered by DYTEST: ", StringComparison.Ordinal) || line.StartsWith("note: DYTEST is green ", StringComparison.Ordinal));
        return (exit, DytestNote == null ? stdout : stdout.Replace(DytestNote + "\n", ""), stderr);
    }

    public string? Host { get; private set; }

    public List<TimeSpan> Waits { get; } = [];

    public void Dispose()
    {
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _host.Dispose();
    }

    public string Scratch(string name) => Directory.CreateDirectory(Path.Combine(_host.Scratch, name)).FullName;

    public TargetBranch FastForwardEligible(Dictionary<string, string[]>? parents = null, string? landsMeanwhile = null)
    {
        GitHub.On("GET", Compare(Tip, Sha), Reply(200, """{ "status": "ahead" }"""));
        return new TargetBranch(GitHub, parents ?? new() { [Sha] = [Tip] }, landsMeanwhile);
    }

    public static string[] Lines(string output) => output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')).ToArray();

    public (int Exit, string Stdout, string Stderr) Merge(string? sha = Sha, bool dryRun = false, string? directory = null, string? pin = Tip, bool realGit = false) =>
        Capture(() => PullRequestMerge.Run(directory ?? Root, new MergeRequest(Number, sha, pin, dryRun), realGit ? Sources with { Commits = root => new GitCommitGraph(root) } : Sources));

    public static string Compare(string baseRef, string head) => $"{Repo}/compare/{baseRef}...{head}?per_page=1";

    public static JsonObject BranchAt(string tip) => JsonNode.Parse($$"""
        {
          "name": "feature/x",
          "commit": { "sha": "{{tip}}" },
          "protected": false,
          "protection": { "enabled": false, "required_status_checks": { "enforcement_level": "off", "contexts": [], "checks": [] } }
        }
        """)!.AsObject();

    public static JsonObject MergeCommitJson(string firstParent) => JsonNode.Parse($$"""
        { "sha": "{{MergeSha}}", "tree": { "sha": "{{Tree}}" }, "parents": [ { "sha": "{{firstParent}}" }, { "sha": "{{Sha}}" } ] }
        """)!.AsObject();

    public static string PassLine(string candidate = Sha, string rubric = "code", string? reviewBase = ReviewBase) =>
        $"PASS - rubric/type: {rubric}; contract DYD-1 description as of 2026-10-29T10:00:00.000Z; candidate {candidate}; "
        + (reviewBase == null ? "" : $"base {reviewBase}; ")
        + $"review {FakeReviews.Key}; "
        + "reviewer/model: claude-opus-5-5; applicable tests 12/12, gates 3/3. Checks: the whole diff holds. Evidence: link.";

    public static string Body(params string[] reviewLines) =>
        "Closes DYD-1.\n\n## Summary\n\nA frame.\n\n## Independent review\n\n" + string.Join("\n\n", reviewLines) + "\n";

    public static JsonObject Pull(string body) => JsonNode.Parse($$"""
        {
          "number": 7,
          "state": "open",
          "merged": false,
          "draft": false,
          "title": "Widgets get a frame",
          "body": {{JsonValue.Create(body).ToJsonString()}},
          "base": { "ref": "feature/x", "sha": "{{Tip}}", "repo": { "full_name": "acme/widgets" } },
          "head": {
            "sha": "{{Sha}}",
            "ref": "tauntphoenix/dyd-1-frame",
            "label": "acme:tauntphoenix/dyd-1-frame",
            "repo": { "full_name": "acme/widgets" }
          }
        }
        """)!.AsObject();

    public static JsonObject MergedPull()
    {
        var pull = Pull(Body(PassLine()));
        pull["state"] = "closed";
        pull["merged"] = true;
        return pull;
    }

    public static JsonObject Suite(string app, string status, string? conclusion, int runs = 1, string? slug = null) => new()
    {
        ["status"] = status,
        ["conclusion"] = conclusion,
        ["latest_check_runs_count"] = runs,
        ["app"] = new JsonObject { ["name"] = app, ["slug"] = slug }
    };

    public static JsonObject Run(string name, string status, string? conclusion) => new()
    {
        ["name"] = name,
        ["status"] = status,
        ["conclusion"] = conclusion
    };

    public static JsonObject Status(string context, string state) => new() { ["context"] = context, ["state"] = state };

    public static JsonObject SuitePage(params JsonObject[] suites) => Page("check_suites", suites);

    public static JsonObject RunPage(params JsonObject[] runs) => Page("check_runs", runs);

    public static JsonObject StatusPage(params JsonObject[] statuses) => Page("statuses", statuses);

    private static JsonObject Page(string name, JsonObject[] items) => new()
    {
        ["total_count"] = items.Length,
        [name] = new JsonArray([.. items])
    };
}
