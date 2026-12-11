namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Text.Json;
using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo guard client</c> run as a host runs its hook (DYD-2424): this build's dydo, spawned with the hook's argv after
/// <c>--</c> and its payload on stdin, its output read to the end. A client whose endpoint is a file cannot start a
/// daemon, so it falls back to the guard in its own process.
/// </summary>
[Collection("Integration")]
public sealed class GuardClientCommandTests : GuardDaemonTestBase
{
    private static readonly TimeSpan RunBound = TimeSpan.FromSeconds(120);

    // Past the client's exit, its output closes at once unless another process holds it.
    private static readonly TimeSpan CloseBound = TimeSpan.FromSeconds(10);

    [Theory]
    [Trait("Job", "contract: DR 075 §8 and DYD-2424 item 5, a fallback's answer is still the one JSON object the host reads, with the agent's notice and the user's systemMessage, and a refusal stays a refusal: PreToolUse allow and deny and PostToolUse, from both hosts")]
    [InlineData("claude", "PreToolUse", "notes.txt", false)]
    [InlineData("claude", "PreToolUse", "secrets/key.txt", true)]
    [InlineData("claude", "PostToolUse", "notes.txt", false)]
    [InlineData("codex", "PreToolUse", "notes.txt", false)]
    [InlineData("codex", "PreToolUse", "secrets/key.txt", true)]
    [InlineData("codex", "PostToolUse", "notes.txt", false)]
    public async Task AFallback_IsLoud_InTheOneObjectTheHostReads(string host, string hookEvent, string path, bool denied)
    {
        var project = await NewProjectAsync("loud", SecretsOffLimits);
        var unusable = Path.Combine(TestDir, "endpoint-is-a-file");
        File.WriteAllText(unusable, "");

        var (exitCode, stdout, stderr) = await RunClientAsync(unusable, project, Payload(host, hookEvent, project, path), Argv(host, hookEvent));

        Assert.True(exitCode == 0, $"exit {exitCode}, expected 0:\n{stderr}");
        using var answer = JsonDocument.Parse(stdout);
        var output = answer.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal(hookEvent, output.GetProperty("hookEventName").GetString());
        Assert.StartsWith("dydo guard fell back to running the full guard itself (unreachable: ", answer.RootElement.GetProperty("systemMessage").GetString());
        var decision = output.TryGetProperty("permissionDecision", out var decided) ? decided.GetString() : null;
        Assert.Equal(denied ? "deny" : null, decision);
        var told = output.GetProperty(denied ? "permissionDecisionReason" : "additionalContext").GetString()!;
        Assert.Contains("NOTICE: dydo guard fell back: its daemon could not answer (unreachable: ", told);
        if (denied)
            Assert.Matches("^BLOCKED: [^\n]*off-limits", told);
    }

    [Fact]
    [Trait("Job", "trap: Claude Code's hooks reference, a hook whose background process keeps its stdout or stderr holds the host, which then blocks the call: the client exits with its output closed while the daemon it started serves on")]
    public async Task AClientThatStartsTheDaemon_ClosesItsOutputAsItExits()
    {
        var project = await NewProjectAsync("detached", SecretsOffLimits);
        var endpoint = new GuardDaemonEndpoint(NewEndpointDirectory());

        var (exitCode, stdout, stderr) = await RunClientAsync(endpoint.Directory, project, Payload("claude", "PreToolUse", project, "notes.txt"), Argv("claude", "PreToolUse"));

        Assert.True((exitCode, stdout) == (0, ""), $"exit {exitCode}, expected 0 and no output:\n{stdout}\n{stderr}");
        Assert.True(endpoint.DaemonHoldsLock(), "no daemon serves after the client exited");
        await StopAsync(endpoint);
    }

    [Fact]
    [Trait("Job", "trap: DYD-2425 blocker 2, a relative --dir reached the daemon unresolved, which resolved it in its own directory, so the client waited at one endpoint while its daemon served another")]
    public async Task ARelativeEndpointDirectory_IsWhereTheDaemonItStartsServes()
    {
        var project = await NewProjectAsync("relative", SecretsOffLimits);
        var endpoint = new GuardDaemonEndpoint(Path.Combine(project, "endpoint"));

        var (exitCode, stdout, stderr) = await RunClientAsync("endpoint", project, Payload("claude", "PreToolUse", project, "notes.txt"), Argv("claude", "PreToolUse"));

        Assert.True((exitCode, stdout) == (0, ""), $"exit {exitCode}, expected 0 and no output:\n{stdout}\n{stderr}");
        Assert.True(endpoint.DaemonHoldsLock(), "no daemon serves the client's endpoint");
        await StopAsync(endpoint);
    }

    private static string[] Argv(string host, string hookEvent) =>
        [.. host == "claude" ? ["--host", "claude"] : Array.Empty<string>(), .. hookEvent == "PostToolUse" ? ["--post-write"] : Array.Empty<string>()];

    // A read of path, as each host's PreToolUse sends it; a landed write, as its PostToolUse does.
    private static string Payload(string host, string hookEvent, string project, string path)
    {
        var payload = new Dictionary<string, object> { ["session_id"] = TestSessionId, ["hook_event_name"] = hookEvent, ["cwd"] = project };
        if (host == "codex")
        {
            payload["turn_id"] = "turn-1";
            payload["tool_name"] = hookEvent == "PostToolUse" ? "apply_patch" : "shell_command";
            payload["tool_input"] = hookEvent == "PostToolUse"
                ? new Dictionary<string, string> { ["command"] = $"*** Begin Patch\n*** Update File: {path}\n@@\n-a\n+b\n*** End Patch\n" }
                : new Dictionary<string, string> { ["command"] = $"cat {path}", ["workdir"] = project };
        }
        else
        {
            payload["tool_name"] = hookEvent == "PostToolUse" ? "Write" : "Read";
            payload["tool_input"] = new Dictionary<string, string> { ["file_path"] = Path.Combine(project, path), ["content"] = "b" };
        }

        return JsonSerializer.Serialize(payload);
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunClientAsync(string endpoint, string project, string payload, string[] argv)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = project,
        };
        foreach (var argument in (string[])[GuardDaemonProcess.DllPath, "guard", "client", "--dir", endpoint, "--", .. argv])
            start.ArgumentList.Add(argument);

        using var client = Process.Start(start)!;
        await client.StandardInput.WriteAsync(payload);
        client.StandardInput.Close();
        var output = Task.WhenAll(client.StandardOutput.ReadToEndAsync(), client.StandardError.ReadToEndAsync());
        using (var bound = new CancellationTokenSource(RunBound))
            await client.WaitForExitAsync(bound.Token);
        Assert.True(await Task.WhenAny(output, Task.Delay(CloseBound)) == output, "the client exited, and its output stayed open");
        var (stdout, stderr) = (output.Result[0], output.Result[1]);
        return (client.ExitCode, stdout, stderr);
    }

    // A call of another version stops a daemon, which leaves it for the client's own.
    private static async Task StopAsync(GuardDaemonEndpoint endpoint)
    {
        await using (var connection = await endpoint.ConnectAsync(TimeSpan.FromSeconds(10)))
        {
            await GuardDaemonProtocol.WriteCallAsync(connection, GuardCall.FromThisProcess("not " + DydoVersion.Current, [], ""));
            await GuardDaemonProtocol.ReadReplyAsync(connection);
        }

        var giveUp = Stopwatch.StartNew();
        while (endpoint.DaemonHoldsLock() && giveUp.Elapsed < ExitBound)
            await Task.Delay(50);
        Assert.False(endpoint.DaemonHoldsLock(), "the daemon the client started did not stop");
    }
}
