namespace DynaDocs.Tests.Integration;

using System.Text.Json;
using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// Cases that drive the guard client's core in this process: a real <c>dydo guard daemon</c> on an endpoint of the
/// case's own, started by the client itself where none serves, and a fake fallback that records each call it runs.
/// Derived classes add [Collection("Integration")].
/// </summary>
public abstract class GuardClientTestBase : GuardDaemonTestBase
{
    protected static readonly GuardClientBudgets Patient = new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(60));
    protected static readonly GuardAnswer FallbackAnswer = new(0, "", "the fallback ran\n");
    protected static readonly string[] ReadNotes = ["--action", "read", "--path", "notes.txt"];

    private readonly List<GuardCall> _fellBackOn = [];

    /// <summary>Every call the fake fallback ran, oldest first.</summary>
    protected IReadOnlyList<GuardCall> FellBackOn
    {
        get
        {
            lock (_fellBackOn)
                return [.. _fellBackOn];
        }
    }

    protected static GuardCall Call(params string[] argv) => GuardCall.FromThisProcess(DydoVersion.Current, argv, "");

    /// <summary>Claude Code's call for a Bash <c>echo hi</c> on <paramref name="hookEvent"/>; a call with no payload when null.</summary>
    protected static GuardCall HookCall(string? hookEvent)
    {
        var payload = hookEvent == null ? "" : JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = hookEvent,
            ["tool_name"] = "Bash",
            ["tool_input"] = new Dictionary<string, string> { ["command"] = "echo hi" },
        });
        return GuardCall.FromThisProcess(DydoVersion.Current, ["--host", "claude"], payload);
    }

    protected static void AssertAnswered(GuardClientResult result) =>
        Assert.True(result.Unanswered == null, $"the daemon did not answer: {result.Unanswered}");

    protected GuardClient Client(string directory, GuardClientBudgets? budgets = null, Func<GuardDaemonLaunch>? start = null) =>
        new(new GuardDaemonEndpoint(directory), start ?? (() => LaunchDaemon(directory)), FallBackAsync, budgets ?? Patient);

    private Task<GuardAnswer> FallBackAsync(GuardCall call)
    {
        lock (_fellBackOn)
            _fellBackOn.Add(call);
        return Task.FromResult(FallbackAnswer);
    }
}
