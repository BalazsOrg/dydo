namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
using static CommitSha;
using static GitHubJson;

/// <summary>
/// The CI rule: every check suite, latest check run and legacy status on the SHA has finished green
/// (<c>success</c>, <c>neutral</c> or <c>skipped</c>; any other or unknown state is not), every check
/// the target's branch protection or rulesets require is among them, and at least one suite holds CI.
/// An inert app's suite that is unfinished and holds no run is not CI and is ignored. Every list is
/// read to its last page.
/// </summary>
internal static class CommitChecks
{
    private const int PageSize = 100;
    private const string RequiredChecks = "the required checks";

    private static readonly HashSet<string> GreenConclusions = ["success", "neutral", "skipped"];

    /// <summary>
    /// Apps, by slug, that leave a suite on a commit and never run anything in it: blacksmith-sh leaves
    /// one queued with zero runs on every bodnarbalazs/dydo and LC commit. Adding an app is a code change
    /// with review; any other app's unfinished suite refuses.
    /// </summary>
    private static readonly HashSet<string> InertApps = ["blacksmith-sh"];

    private static readonly HashSet<string> KeptRules = ["deletion", "non_fast_forward", "required_status_checks"];

    /// <summary>
    /// Null when the checks are green, else the refusal reason. <paramref name="ignored"/> names each
    /// inert app's suite the rule ignored, so no suite is hidden silently (DYD-1105); a refusal names
    /// them too.
    /// </summary>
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

    /// <summary>
    /// What the target asks of a merge that neither <see cref="Refusal"/> nor an unforced two-parent move answers, or null.
    /// GitHub lets some accounts past such a rule, so its silence would prove nothing.
    /// </summary>
    public static string? Unchecked(IGitHubApi github, string repo, string sha, string target, JsonNode branch)
    {
        if (At(branch, "protection", "enabled") is not JsonValue enabled || !enabled.TryGetValue<bool>(out var on) || on)
            return $"{target} has branch protection";
        var rules = Rules(github, repo, sha, target).Select(rule => Text(rule, "type")!).Except(KeptRules).ToList();
        return rules.Count == 0 ? null : $"{target}'s rules ask for {string.Join(", ", rules)}";
    }

    // Only recognized unfinished states and a valid zero run count establish the listed-app exception.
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

    // Branch protection's checks count only while it enforces them; rulesets list theirs per rule. A check that either
    // ties to an app is met by that app's run alone: anyone who can push can post a commit status of any name.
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

    // With protection switched off, a level that is not there means no checks. A blank one switches nothing off: what is listed beside it counts.
    private static bool RequiresChecks(JsonNode branch, string sha) => Text(branch, "protection", "required_status_checks", "enforcement_level") switch
    {
        "off" => false,
        { Length: > 0 } => true,
        var level => YesNo(branch, "protection", "enabled") == false ? level != null : throw Unread(sha, "GitHub's answer does not say whether branch protection requires checks")
    };

    // GitHub names each check in "contexts", and in "checks" too with its app, where -1 is any app. A GitHub that sends
    // no "checks" ties none to an app; one it sends has to be a whole list, or a tie could go unseen.
    private static IEnumerable<Check> FromProtection(JsonNode? protection, string sha)
    {
        var contexts = List(protection, "contexts") ?? throw NoList(sha, RequiredChecks);
        var tied = protection is JsonObject members && !members.ContainsKey("checks") ? [] : List(protection, "checks") ?? throw NoList(sha, RequiredChecks);
        var checks = tied.Select(check => new Check(Text(check, "context"), At(check, "app_id")?.ToJsonString() == "-1" ? null : Id(check, "app_id"))).ToList();
        return checks.Concat(contexts.Select(context => Text(context))
            .Where(context => checks.All(check => check.Name != context)).Select(context => new Check(context, null)));
    }

    // An id that is there but is no number is one no app has.
    private static long? Id(JsonNode node, params string[] path)
    {
        if (At(node, path) is not { } id)
            return null;
        return id is JsonValue value && value.TryGetValue<long>(out var number) ? number : -1;
    }

    /// <summary>A check by name, and the app it comes from or must come from; null for a commit status, and for any app.</summary>
    private sealed record Check(string? Name, long? App);

    private static IEnumerable<JsonNode> Rules(IGitHubApi github, string repo, string sha, string target) =>
        Pages(github, $"{repo}/rules/branches/{target}", sha, PlanHasNoRulesets)
            .Select(rule => Text(rule, "type") is { Length: > 0 } ? rule : throw Unread(sha, "a rule in GitHub's answer has no type"));

    // A private repository on GitHub's free plan cannot have rulesets, and GitHub answers 403 asking for
    // an upgrade; any other refusal to show them stays an error.
    private static bool PlanHasNoRulesets(GitHubReply reply) =>
        reply.Status == 403 && reply.Message.Contains("Upgrade to GitHub", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<JsonNode> Pages(IGitHubApi github, string path, string sha, params string[] items) =>
        Pages(github, path, sha, _ => false, items);

    private static long? Count(JsonNode? page) => At(page, "total_count") is JsonValue value && value.TryGetValue<long>(out var count) ? count : null;

    private static MergeStop NoList(string sha, string what) => Unread(sha, $"GitHub's answer holds no list of {what}");

    private static MergeStop Unread(string sha, string why) => MergeStop.ToolError($"could not read the checks on {Short(sha)}: {why}");

    // An empty path reads a page that is itself the array; a reply <paramref name="none"/> accepts lists nothing. Any other page
    // says how many rows all pages hold.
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
