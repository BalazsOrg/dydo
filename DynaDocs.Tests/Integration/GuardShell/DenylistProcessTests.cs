namespace DynaDocs.Tests.Integration.GuardShell;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using DynaDocs.Tests.EndToEnd;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The dangerous rules in a dydo process the case starts, for what only a fresh process shows: the
/// culture the rules are built in (B23) and a rule that runs out of its match budget (B20). The
/// built <c>dydo.dll</c> runs <c>guard --host claude</c> with a Bash hook payload on stdin, in a
/// project <c>dydo init</c> made, under a runtimeconfig that differs from dydo's only in allowing
/// startup hooks. <see cref="StartupHook"/> arms the culture or the timeout before Main.
/// </summary>
[Collection("EndToEnd")]
public sealed class DenylistProcessTests(EndToEndFixture fixture) : GuardHookCaseBase
{
    private const string StartupHooksSwitch = "System.StartupHookProvider.IsSupported";

    // A guard call ends in well under a second; the bound only stops a hung child from stalling the run.
    private static readonly TimeSpan ChildDeadline = TimeSpan.FromSeconds(60);

    // Variables a developer or runner profile may set that would reach the child and change it:
    // shell start-up files, proxies, the globalization mode the culture rows need, a startup hook of
    // its own, dydo's own, and every XDG folder. HostIsolation's homes and git clearing come on top.
    private static readonly string[] Cleared =
    [
        "BASH_ENV", "ENV", "SHELL", "http_proxy", "https_proxy", "all_proxy", "no_proxy", "HTTP_PROXY", "HTTPS_PROXY",
        "ALL_PROXY", "NO_PROXY", "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY",
        "DOTNET_STARTUP_HOOKS",
    ];

    // Each rule here refuses the command with invariant case folding, and a Turkish or Azeri fold
    // of the rule misses it: the command's I or i is not the rule's (DYD-610).
    private static readonly string[] TurkishMisses =
    [
        "GIT PUSH --FORCE", "GIT REFLOG EXPIRE --EXPIRE=NOW", "DISKUTIL ERASEDISK", "GH API X -X DELETE",
        "GH REPO EDIT --VISIBILITY=PUBLIC", "KEEPASSXC-CLI", "OP SIGNIN", "SECURITY FIND-INTERNET-PASSWORD", "BITWARDEN.APP",
    ];

    public static TheoryData<string, string> CultureRows()
    {
        var rows = new TheoryData<string, string>();
        foreach (var culture in new[] { "tr-TR", "az-Latn-AZ" })
            foreach (var command in TurkishMisses)
                rows.Add(culture, command);
        return rows;
    }

    [Theory]
    [Trait("Job", "trap: DYD-610 rules built in a Turkish or Azeri culture folded case by it and let the command through")]
    [MemberData(nameof(CultureRows))]
    public async Task GuardStartedInATurkishCasingCulture_RefusesTheCommand(string culture, string command)
    {
        await InitProjectAsync();

        var result = Guard(command, (StartupHook.CultureVariable, culture));

        // No marker: the hook did not run, or it threw because the culture or its casing data is missing.
        Assert.True(result.Stderr.Contains(StartupHook.CultureMarker + culture, StringComparison.Ordinal), $"culture not set:\n{result.Stderr}");
        AssertDangerousDeny(result, $"{culture} let `{command}` through");
    }

    // B20: a rule past its budget refuses the call as too complex to verify, on every try. No
    // command can time a linear rule out on demand (DYD-610), so the hook makes one rule throw the
    // timeout a Regex throws: the first rule, or the last, which the guard reaches only after every
    // other rule has read the command (the old trap faulted that late Python fallback). The marker
    // shows the selected rule ran and threw. The command is harmless, so only the timeout refuses it.
    [Theory]
    [Trait("Job", "trap: DYD-723 a rule that times out, first or after every other rule, must fail closed as too complex to verify on every attempt")]
    [InlineData("first", "echo ready")]
    [InlineData("first", "git status --short")]
    [InlineData("last", "echo ready")]
    [InlineData("last", "git status --short")]
    public async Task RuleTimeout_RefusesAsTooComplexOnEveryAttempt(string rule, string command)
    {
        await InitProjectAsync();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var firedLog = Path.Combine(HostScratch, $"fired-{attempt}.log");
            var result = Guard(command, (StartupHook.TimeoutVariable, rule), (StartupHook.FiredLogVariable, firedLog));
            // "rule <index> of <count>": the first rule is index 0, the last is count - 1.
            var marks = File.Exists(firedLog) ? File.ReadAllLines(firedLog) : [];
            var fired = marks.Where(line => line.StartsWith(StartupHook.FiredMarker, StringComparison.Ordinal))
                .Select(line => line[StartupHook.FiredMarker.Length..].Trim().Split(" of ").Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToList();
            Assert.True(fired.Count == 1 && fired[0][0] == (rule == "first" ? 0 : fired[0][1] - 1) && fired[0][1] > 1,
                $"the {rule} rule's fault did not fire exactly once: {string.Join(" | ", marks)}\n{result.Stderr}");
            var reason = AssertDangerousDeny(result, $"a timed-out {rule} rule let `{command}` through on try {attempt + 1}");
            Assert.Contains("too complex to verify", reason, StringComparison.OrdinalIgnoreCase);
        }
    }

    // B20's budget: the spec gives every rule a 250 ms match timeout. The hook reads the timeout of
    // each Regex a rule runs from the rule object the guard runs, and changes no verdict.
    [Fact]
    [Trait("Job", "contract: guard-system-denylist.md every rule has a 250 ms match timeout")]
    public async Task EveryRegexRule_HasTheSpecifiedMatchTimeout()
    {
        await InitProjectAsync();

        var (result, budgets, matched) = GuardReadingBudgets("echo ready");

        // Rules matched by a method are read through the rule that refuses their command: the
        // password store below; the interpreter rules are L2's.
        var read = budgets.Values.Where(rule => rule.Kind == StartupHook.RegexKind).Select(rule => rule.Ms).ToList();
        Assert.True(read.Count >= 30 && read.All(ms => ms.Length == 1), $"too few rules with a Regex reported: {string.Join(" | ", budgets.Keys)}");
        Assert.All(read.SelectMany(ms => ms), ms => Assert.Equal(250, ms));
        Assert.Empty(matched);
        Assert.True(result.ExitCode == 0 && result.Stdout == "", $"the budget read changed the verdict: {result.Stdout}\n{result.Stderr}");
    }

    // B20's budget for B16's rule: the password store is refused by a rule that asks the shell
    // reading whether pass runs, after a Regex reads the raw text. The case finds that rule as the
    // one that refused a password-store run, and reads its Regex's timeout.
    [Fact]
    [Trait("Job", "contract: guard-system-denylist.md every rule has a 250 ms match timeout, the password-store rule's included")]
    public async Task PasswordStoreRule_HasTheSpecifiedMatchTimeout()
    {
        await InitProjectAsync();

        var (result, budgets, matched) = GuardReadingBudgets("pass show prod/aws");

        AssertDangerousDeny(result, "the budget read let `pass show prod/aws` through");
        var rule = Assert.Single(matched);
        Assert.True(budgets.TryGetValue(rule, out var read) && read.Ms.Length > 0, $"no Regex budget read for rule {rule}: {string.Join(" | ", budgets.Keys)}");
        Assert.All(read.Ms, timeout => Assert.Equal(250, timeout));
    }

    // DYD-3548 proof, not a suite test: the budget of every rule, method rules included, reading
    // each Regex a rule's method reaches two calls deep. Writes the table to DYD3548_BUDGET_OUT.
    [Fact]
    [Trait("Job", "proof: DYD-3548 B20 budget of every dangerous rule, removed after its run")]
    public async Task BudgetProof_EveryRule()
    {
        await InitProjectAsync();

        var (_, budgets, _) = GuardReadingBudgets("echo ready");
        var (_, _, python) = GuardReadingBudgets("python - <<'EOF'\nprint(1)\nEOF");
        var table = budgets.Select(rule => $"{rule.Key}: {rule.Value.Kind}: {string.Join(",", rule.Value.Ms)}")
            .Append("python-stdin probe matched: " + string.Join(" | ", python));
        if (Environment.GetEnvironmentVariable("DYD3548_BUDGET_OUT") is { Length: > 0 } outPath)
            File.WriteAllLines(outPath, table);
        var wrong = budgets.Where(rule => !python.Contains(rule.Key) && (rule.Value.Ms.Length == 0 || rule.Value.Ms.Any(ms => ms != 250)))
            .Select(rule => $"{rule.Key} {rule.Value.Kind}: [{string.Join(",", rule.Value.Ms)}]").ToList();
        Assert.True(wrong.Count == 0, "rules without a 250 ms budget on every Regex they reach: " + string.Join(" | ", wrong));
    }

    // Runs the guard with the budget read armed; returns each rule's kind and Regex budgets by
    // "<index> of <count>", and the rules that matched.
    private ((int ExitCode, string Stdout, string Stderr) Result, Dictionary<string, (string Kind, double[] Ms)> Budgets, List<string> Matched)
        GuardReadingBudgets(string command)
    {
        var log = Path.Combine(HostScratch, "budget.log");
        File.Delete(log);
        var result = Guard(command, (StartupHook.TimeoutVariable, "budget"), (StartupHook.FiredLogVariable, log));
        var lines = File.Exists(log) ? File.ReadAllLines(log) : [];
        var budgets = lines.Where(l => l.StartsWith(StartupHook.BudgetMarker, StringComparison.Ordinal))
            .Select(l => l[StartupHook.BudgetMarker.Length..].Split(": "))
            .ToDictionary(parts => parts[0], parts => (parts[1], parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(ms => double.Parse(ms, CultureInfo.InvariantCulture)).ToArray()));
        Assert.True(budgets.Count > 0, $"no budget read:\n{result.Stderr}");
        var matched = lines.Where(l => l.StartsWith(StartupHook.MatchedMarker, StringComparison.Ordinal))
            .Select(l => l[StartupHook.MatchedMarker.Length..]).ToList();
        return (result, budgets, matched);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-denylist.md a harmless command is allowed when no rule times out, in a fresh child with nothing armed")]
    [InlineData("echo ready")]
    [InlineData("git status --short")]
    public async Task WithoutTheTimeout_TheSameCommandIsAllowed(string command)
    {
        await InitProjectAsync();

        var result = Guard(command, null);

        Assert.True(result.ExitCode == 0 && result.Stdout == "", $"exit {result.ExitCode}\n{result.Stdout}\n{result.Stderr}");
    }

    private static string AssertDangerousDeny((int ExitCode, string Stdout, string Stderr) result, string message)
    {
        Assert.True(result.ExitCode == 0 && result.Stdout.Length > 0, $"{message}: exit {result.ExitCode}\n{result.Stderr}");
        using var json = JsonDocument.Parse(result.Stdout);
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal("deny", output.GetProperty("permissionDecision").GetString());
        var reason = output.GetProperty("permissionDecisionReason").GetString()!;
        Assert.True(reason.StartsWith("BLOCKED:", StringComparison.Ordinal) && reason.Contains("dangerous", StringComparison.OrdinalIgnoreCase),
            $"{message}: refused, but not as a dangerous command:\n{reason}");
        return reason;
    }

    private (int ExitCode, string Stdout, string Stderr) Guard(string command, (string Name, string Value)? arm,
        (string Name, string Value)? also = null)
    {
        var dll = fixture.DllPath;
        var runtimeConfig = JsonNode.Parse(File.ReadAllText(Path.ChangeExtension(dll, ".runtimeconfig.json")))!;
        runtimeConfig["runtimeOptions"]!["configProperties"]![StartupHooksSwitch] = true;
        var runtimeConfigPath = Path.Combine(HostScratch, "dydo.runtimeconfig.json");
        File.WriteAllText(runtimeConfigPath, runtimeConfig.ToJsonString());

        // The host the test run itself uses, so no PATH entry chooses another dotnet.
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } path && File.Exists(path) ? path : "dotnet";
        var start = new ProcessStartInfo(host)
        {
            WorkingDirectory = TestDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { "exec", "--runtimeconfig", runtimeConfigPath, "--depsfile", Path.ChangeExtension(dll, ".deps.json"),
                     dll, "guard", "--host", "claude" })
            start.ArgumentList.Add(argument);
        foreach (var name in start.Environment.Keys.ToList())
            if (Cleared.Contains(name) || name.StartsWith("XDG_", StringComparison.Ordinal) || name.StartsWith("DYDO_", StringComparison.Ordinal)
                || name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase))
                start.Environment.Remove(name);
        foreach (var name in new[] { "HOME", "CLAUDE_CONFIG_DIR", "CODEX_HOME" })
            start.Environment[name] = Environment.GetEnvironmentVariable(name);
        if (arm is var (armName, armValue))
        {
            start.Environment["DOTNET_STARTUP_HOOKS"] = typeof(StartupHook).Assembly.Location;
            start.Environment[armName] = armValue;
        }
        if (also is var (alsoName, alsoValue)) start.Environment[alsoName] = alsoValue;

        using var process = Process.Start(start)!;
        process.StandardInput.Write(Hook("Bash", new { command }));
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        // A hung child fails the row instead of stalling the run (DYD-3519), as the DYD-723 bound rows do.
        if (!process.WaitForExit(ChildDeadline))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            Assert.Fail($"the guard child was still running after {ChildDeadline.TotalSeconds:0} s and was killed");
        }
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
