namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json;
using System.Text.Json.Nodes;

public abstract class GuardHookCaseBase : GuardHookTestBase, IAsyncLifetime
{
    protected const string ProtectedRefusal = "BLOCKED: Path is protected";
    protected const string OffLimitsRefusal = "BLOCKED: Path is off-limits";

    private readonly Dictionary<string, string?> _saved = [];
    private HostIsolation? _host;

    protected GuardHookCaseBase() : base(FixtureRoot.Path)
    {
    }

    protected string HostScratch => Host.Scratch;

    protected string ClaudeConfigDir => Host.ClaudeConfigDir;

    protected string CodexHome => Host.CodexHome;

    private HostIsolation Host => _host ?? throw new InvalidOperationException("The case has not started.");

    public Task InitializeAsync()
    {
        var foreign = FixtureRoot.ConfigsDeciding(TestDir).Union(FixtureRoot.ConfigsDeciding(Environment.CurrentDirectory)).ToList();
        Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");

        _host = new HostIsolation(FixtureRoot.Path);
        foreach (var (name, value) in _host.Variables)
        {
            _saved[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Environment.CurrentDirectory = TestDir;
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _host?.Dispose();
        return Task.CompletedTask;
    }

    protected new async Task<CommandResult> InitProjectAsync(string integration = "none")
    {
        var result = await base.InitProjectAsync(integration);
        result.AssertSuccess();
        return result;
    }

    protected static FileStream? MakeUnopenable(string path)
    {
        FileStream? holder = null;
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(path, "{}");
            holder = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        else
        {
            File.Delete(path);
            File.CreateSymbolicLink(path, Path.GetFileName(path));
        }

        try
        {
            Assert.True(File.Exists(path), $"{path} should exist");
            Assert.ThrowsAny<IOException>(() => File.ReadAllBytes(path));
            return holder;
        }
        catch
        {
            holder?.Dispose();
            throw;
        }
    }

    protected static string Hook(string toolName, object toolInput, string? agentId = null, string? cwd = null,
        bool codex = false, string? sessionId = TestSessionId, string? hookEvent = "PreToolUse")
    {
        var payload = new Dictionary<string, object?> { ["session_id"] = sessionId, ["tool_name"] = toolName, ["tool_input"] = toolInput };
        if (hookEvent != null) payload["hook_event_name"] = hookEvent;
        if (agentId != null) payload["agent_id"] = agentId;
        if (cwd != null) payload["cwd"] = cwd;
        if (codex) payload["turn_id"] = "turn-1";
        return JsonSerializer.Serialize(payload);
    }

    protected static string Bash(string command, string? agentId = null, string? sessionId = TestSessionId) =>
        Hook("Bash", new { command }, agentId, sessionId: sessionId);

    protected static string FileTool(string toolName, string path, string? agentId = null) =>
        Hook(toolName, new Dictionary<string, string> { ["file_path"] = path, ["content"] = "x" }, agentId);

    protected static string ApplyPatch(string? cwd, string? agentId, params string[] body) =>
        ApplyPatchWith("\n", cwd, agentId, body);

    protected static string ApplyPatchWith(string newline, string? cwd, string? agentId, params string[] body) =>
        Hook("apply_patch", new { command = string.Join(newline, ["*** Begin Patch", .. body, "*** End Patch"]) + newline },
            agentId, cwd, codex: true);

    protected void AddNudges(params (string Pattern, string Message, string Severity, string? Match)[] nudges)
    {
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        var list = config["nudges"] as JsonArray ?? [];
        foreach (var (pattern, message, severity, match) in nudges)
        {
            var nudge = new JsonObject { ["pattern"] = pattern, ["message"] = message, ["severity"] = severity };
            if (match != null) nudge["match"] = match;
            list.Add(nudge);
        }
        config["nudges"] = list;
        WriteFile("dydo.json", config.ToJsonString());
    }

    protected void RemoveNudge(string pattern)
    {
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        var list = (JsonArray)config["nudges"]!;
        foreach (var nudge in list.Where(n => (string?)n!["pattern"] == pattern).ToList())
            list.Remove(nudge);
        WriteFile("dydo.json", config.ToJsonString());
    }

    protected static string Decision(CommandResult result)
    {
        if (result.IsPreToolUseAllowed) return "allow";
        result.AssertPreToolUseDenied();
        return "deny";
    }
}
