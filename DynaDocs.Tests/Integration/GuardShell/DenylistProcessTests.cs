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
    // each rule a Regex matches from the rule object the guard runs, and changes nothing.
    [Fact]
    [Trait("Job", "contract: guard-system-denylist.md every rule has a 250 ms match timeout")]
    public async Task EveryRegexRule_HasTheSpecifiedMatchTimeout()
    {
        await InitProjectAsync();

        var result = Guard("echo ready", (StartupHook.TimeoutVariable, "budget"));

        var line = result.Stderr.Split('\n').Single(l => l.StartsWith(StartupHook.BudgetMarker, StringComparison.Ordinal));
        var budgets = line[StartupHook.BudgetMarker.Length..].Trim().Split(',').Select(ms => double.Parse(ms, CultureInfo.InvariantCulture)).ToList();
        Assert.True(budgets.Count >= 30, $"too few Regex rules reported: {line}");
        Assert.All(budgets, ms => Assert.Equal(250, ms));
        Assert.True(result.ExitCode == 0 && result.Stdout == "", $"the budget read changed the verdict: {result.Stdout}\n{result.Stderr}");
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
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
