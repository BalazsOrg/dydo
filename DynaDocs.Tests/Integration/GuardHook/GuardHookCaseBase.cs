namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// The guard hook as a host meets it: a PreToolUse payload on stdin, the answer read from the exit
/// code, stdout and stderr (dydo/understand/guard-system-hook.md). Each case starts from a fresh
/// <c>dydo init</c> project in its own directory under <see cref="FixtureRoot"/>, with the machine's
/// homes swapped for scratch ones (<see cref="HostIsolation"/>).
/// </summary>
public abstract class GuardHookCaseBase : GuardHookTestBase, IAsyncLifetime
{
    protected const string ProtectedRefusal = "BLOCKED: Path is protected";
    protected const string OffLimitsRefusal = "BLOCKED: Path is off-limits";

    // A field initializer runs before IntegrationTestBase's constructor, which allocates TestDir
    // under the temp folder; this constructor's body runs after it and restores the temp folder,
    // which a throw in that constructor restores too. A temp folder below a dydo.json throws here,
    // before anything is set or allocated.
    private readonly IDisposable _tempFolder = FixtureRoot.AsTempFolder();
    private readonly Dictionary<string, string?> _saved = [];
    private HostIsolation? _host;

    protected GuardHookCaseBase() => _tempFolder.Dispose();

    /// <summary>The case's scratch folder, outside the project; the homes below sit in it.</summary>
    protected string HostScratch => Host.Scratch;

    protected string ClaudeConfigDir => Host.ClaudeConfigDir;

    protected string CodexHome => Host.CodexHome;

    private HostIsolation Host => _host ?? throw new InvalidOperationException("The case has not started.");

    /// <summary>
    /// Checks that no dydo.json sits at or above the project or the working directory dydo walks up
    /// from, on either's real path, then swaps the homes. A polluted machine fails here, before any
    /// row's answer, and before any variable is set.
    /// </summary>
    public Task InitializeAsync()
    {
        var foreign = FixtureRoot.ConfigsDeciding(TestDir).Union(FixtureRoot.ConfigsDeciding(Environment.CurrentDirectory)).ToList();
        Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");

        _host = new HostIsolation();
        foreach (var (name, value) in _host.Variables)
        {
            _saved[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _host?.Dispose();
        return Task.CompletedTask;
    }

    /// <summary><c>dydo init</c> in the case's project. An init that fails stops the case at setup.</summary>
    protected new async Task<CommandResult> InitProjectAsync(string integration = "none")
    {
        var result = await base.InitProjectAsync(integration);
        result.AssertSuccess();
        return result;
    }

    /// <summary>
    /// Makes <paramref name="path"/> a file that exists but cannot be opened, for every user, root
    /// included. Off Windows it is a symbolic link to itself, which no open can follow; on Windows a
    /// handle with no sharing holds it, until the result is disposed. Neither a POSIX mode, which root
    /// reads through, nor a POSIX lock, which DOTNET_SYSTEM_IO_DISABLEFILELOCKING turns off, decides
    /// it. The fixture checks itself: the file exists, as a reader checks first, and reading it throws.
    /// A failed check releases the handle before it fails the case.
    /// </summary>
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

    /// <summary>A hook payload as Claude Code or Codex sends it. A Codex call carries a turn_id.</summary>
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

    /// <summary>Codex's real apply_patch payload: the whole patch in tool_input.command, no file_path.</summary>
    protected static string ApplyPatch(string? cwd, string? agentId, params string[] body) =>
        ApplyPatchWith("\n", cwd, agentId, body);

    /// <summary>The same payload with every patch line ended by <paramref name="newline"/>: "\r\n" on Windows.</summary>
    protected static string ApplyPatchWith(string newline, string? cwd, string? agentId, params string[] body) =>
        Hook("apply_patch", new { command = string.Join(newline, ["*** Begin Patch", .. body, "*** End Patch"]) + newline },
            agentId, cwd, codex: true);

    /// <summary>Appends nudges to the dydo.json init wrote, so the shipped ones stay in force.</summary>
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

    /// <summary>Removes every nudge whose pattern is <paramref name="pattern"/> from dydo.json.</summary>
    protected void RemoveNudge(string pattern)
    {
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        var list = (JsonArray)config["nudges"]!;
        foreach (var nudge in list.Where(n => (string?)n!["pattern"] == pattern).ToList())
            list.Remove(nudge);
        WriteFile("dydo.json", config.ToJsonString());
    }

    /// <summary>"deny" or "allow", as a host reads the answer; anything else fails the case.</summary>
    protected static string Decision(CommandResult result)
    {
        if (result.IsPreToolUseAllowed) return "allow";
        result.AssertPreToolUseDenied();
        return "deny";
    }
}
