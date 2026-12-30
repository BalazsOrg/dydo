namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
using static CommitSha;
using static GitHubJson;

internal static class CommitChecks
{
    private const int PageSize = 100;
    private const string RequiredChecks = "the required checks";

    private static readonly HashSet<string> GreenConclusions = ["success", "neutral", "skipped"];

    private static readonly HashSet<string> InertApps = ["blacksmith-sh"];

    private static readonly HashSet<string> KeptRules = ["deletion", "non_fast_forward", "required_status_checks"];

    public static string? Refusal(IGitHubApi github, string repo, string sha, string target, JsonNode branch,
        out IReadOnlyList<string> ignored)
    {
        var commit = $"{repo}/commits/{sha}";
        var all = Pages(github, $"{commit}/check-suites", sha, "check_suites").ToList();
        ignored = [.. all.Where(IsInert).Select(suite => $"inert app {Text(suite, "app", "slug")} ({Text(suite, "status")}, no runs)")];
        var named = string.Concat(ignored.Select(suite => $"; ignored {suite}"));
        var suites = all.Where(suite => !IsInert(suite)).ToList();
        if (suites.Count == 0)
            return $"no checks reported on {Short(sha)}; wait for CI, or this repo runs no CI for PRs into {target}{named}";

        var runs = Pages(github, $"{commit}/check-runs?filter=latest", sha, "check_runs").ToList();
        var statuses = Pages(github, $"{commit}/status", sha, "statuses").ToList();
        var present = runs.Select(run => new Check(Text(run, "name"), Id(run, "app", "id"))).Concat(statuses.Select(status => new Check(Text(status, "context"), null))).ToList();
        List<string> problems =
        [
            .. suites.Select(suite => CheckProblem(Text(suite, "app", "slug") ?? Text(suite, "app", "name"), suite)).OfType<string>(),
            .. runs.Select(run => CheckProblem(Text(run, "name"), run)).OfType<string>(),
            .. statuses.Where(status => Text(status, "state") != "success")
                .Select(status => $"{Text(status, "context")} {Text(status, "state") ?? "unknown"}"),
            .. Required(github, repo, sha, target, branch).Where(required => !present.Any(check => check.Name == required.Name && (required.App ?? check.App) == check.App))
                .Select(required => $"{required.Name}{(required.App is { } app ? $" from app {app}" : "")} missing")
        ];
        return problems.Count == 0 ? null : $"checks on {Short(sha)} are not green: {string.Join("; ", problems)}{named}";
    }

    public static string? Unchecked(IGitHubApi github, string repo, string sha, string target, JsonNode branch)
    {
        if (At(branch, "protection", "enabled") is not JsonValue enabled || !enabled.TryGetValue<bool>(out var on) || on)
            return $"{target} has branch protection";
        var rules = Rules(github, repo, sha, target).Select(rule => Text(rule, "type")!).Except(KeptRules).ToList();
        return rules.Count == 0 ? null : $"{target}'s rules ask for {string.Join(", ", rules)}";
    }

    private static bool IsInert(JsonNode suite) =>
        Text(suite, "app", "slug") is { } slug && InertApps.Contains(slug)
        && Text(suite, "status") is "queued" or "in_progress" or "pending" or "requested" or "waiting"
        && At(suite, "latest_check_runs_count") is JsonValue count && count.TryGetValue<long>(out var runs) && runs == 0;

    private static string? CheckProblem(string? name, JsonNode check)
    {
        var status = Text(check, "status");
        if (status != "completed")
            return $"{name} {status ?? "unknown"}";
        var conclusion = Text(check, "conclusion");
        return conclusion != null && GreenConclusions.Contains(conclusion) ? null : $"{name} {conclusion ?? "no conclusion"}";
    }

    private static IEnumerable<Check> Required(IGitHubApi github, string repo, string sha, string target, JsonNode branch)
    {
        var protection = At(branch, "protection", "required_status_checks");
        IEnumerable<Check> fromProtection = !RequiresChecks(branch, sha)
            ? []
            : FromProtection(protection, sha);
        var fromRulesets = Rules(github, repo, sha, target)
            .Where(rule => Text(rule, "type") == "required_status_checks")
            .SelectMany(rule => (List(rule, "parameters", "required_status_checks") ?? throw NoList(sha, RequiredChecks))
                .Select(check => new Check(Text(check, "context"), Id(check, "integration_id"))));
        return fromProtection.Concat(fromRulesets).Select(check => check.Name != null ? check : throw NoList(sha, RequiredChecks)).Distinct();
    }

    private static bool RequiresChecks(JsonNode branch, string sha) => Text(branch, "protection", "required_status_checks", "enforcement_level") switch
    {
        "off" => false,
        { Length: > 0 } => true,
        var level => YesNo(branch, "protection", "enabled") == false ? level != null : throw Unread(sha, "GitHub's answer does not say whether branch protection requires checks")
    };

    // QUIRK(GitHub): it names each check in contexts, and in checks with its app, where -1 is any app.
    private static IEnumerable<Check> FromProtection(JsonNode? protection, string sha)
    {
        var contexts = List(protection, "contexts") ?? throw NoList(sha, RequiredChecks);
        var tied = protection is JsonObject members && !members.ContainsKey("checks") ? [] : List(protection, "checks") ?? throw NoList(sha, RequiredChecks);
        var checks = tied.Select(check => new Check(Text(check, "context"), At(check, "app_id")?.ToJsonString() == "-1" ? null : Id(check, "app_id"))).ToList();
        return checks.Concat(contexts.Select(context => Text(context))
            .Where(context => checks.All(check => check.Name != context)).Select(context => new Check(context, null)));
    }

    private static long? Id(JsonNode node, params string[] path)
    {
        if (At(node, path) is not { } id)
            return null;
        return id is JsonValue value && value.TryGetValue<long>(out var number) ? number : -1;
    }

    private sealed record Check(string? Name, long? App);

    private static IEnumerable<JsonNode> Rules(IGitHubApi github, string repo, string sha, string target) =>
        Pages(github, $"{repo}/rules/branches/{target}", sha, PlanHasNoRulesets)
            .Select(rule => Text(rule, "type") is { Length: > 0 } ? rule : throw Unread(sha, "a rule in GitHub's answer has no type"));

    // QUIRK(GitHub): on its free plan a private repository answers 403 for rulesets, which means there are none.
    private static bool PlanHasNoRulesets(GitHubReply reply) =>
        reply.Status == 403 && reply.Message.Contains("Upgrade to GitHub", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<JsonNode> Pages(IGitHubApi github, string path, string sha, params string[] items) =>
        Pages(github, path, sha, _ => false, items);

    private static long? Count(JsonNode? page) => At(page, "total_count") is JsonValue value && value.TryGetValue<long>(out var count) ? count : null;

    private static MergeStop NoList(string sha, string what) => Unread(sha, $"GitHub's answer holds no list of {what}");

    private static MergeStop Unread(string sha, string why) => MergeStop.ToolError($"could not read the checks on {Short(sha)}: {why}");

    private static IEnumerable<JsonNode> Pages(IGitHubApi github, string path, string sha, Func<GitHubReply, bool> none,
        params string[] items)
    {
        var separator = path.Contains('?') ? '&' : '?';
        var what = items.LastOrDefault();
        var seen = 0L;
        for (var page = 1; ; page++)
        {
            var reply = github.Send("GET", $"{path}{separator}per_page={PageSize}&page={page}");
            if (none(reply))
                yield break;
            if (reply.Status != 200)
                throw Unread(sha, reply.Reason);
            var listed = List(reply.Json, items) ?? throw NoList(sha, what ?? "rules");
            var total = what == null ? 0 : Count(reply.Json) ?? throw Unread(sha, $"GitHub's answer does not say how many {what} there are");
            seen += listed.Count;
            foreach (var item in listed)
                yield return item;
            if (listed.Count == PageSize)
                continue;
            if (seen < total)
                throw Unread(sha, $"GitHub's answer lists {seen} of {total} {what}");
            yield break;
        }
    }
}
