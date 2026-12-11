namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;
using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;
using DynaDocs.Utils;

/// <summary>
/// What keeps one warm daemon's calls apart (DYD-2395 round 1): work a call leaves running, the culture
/// each caller matches in, the one endpoint every process of a user finds, and the idle deadline only
/// a served call moves.
/// </summary>
[Collection("Integration")]
public sealed class GuardDaemonIsolationTests : GuardDaemonTestBase
{
    private const string Credit = "<!-- Adapted from someone/skills grill at 0123456 (MIT). -->";

    [SkippableFact]
    [Trait("Job", "trap: DYD-2395 blocker 2, a post-write check abandoned at its deadline outlived its call in the warm daemon; the call is answered as a fresh process answers it, then the daemon retires before any other call")]
    public async Task ASlowPostWriteCheck_IsAnswered_ThenTheDaemonRetires()
    {
        Skip.If(OperatingSystem.IsWindows(), "a FIFO needs a POSIX host");
        var daemon = Serve(NewEndpointDirectory());
        var good = await NewProjectAsync("good", "## Off-Limits\n```\n.env\n```\n");
        var stuck = await NewProjectAsync("stuck", "## Off-Limits\n```\n.env\n```\n");
        var goodSkill = Path.Combine(good, "skills", "grill", "SKILL.md");
        var stuckSkill = Path.Combine(stuck, "skills", "tdd", "SKILL.md");
        foreach (var skill in new[] { goodSkill, stuckSkill })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(skill)!);
            File.WriteAllText(skill, $"# Skill\n{Credit}\n");
        }
        // The check blocks reading the second project's dydo.json until its 5-second deadline.
        File.Delete(Path.Combine(stuck, "dydo.json"));
        using (var fifo = Process.Start("mkfifo", Path.Combine(stuck, "dydo.json")))
            fifo.WaitForExit();
        var payload = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["session_id"] = TestSessionId, ["hook_event_name"] = "PostToolUse", ["tool_name"] = "apply_patch", ["turn_id"] = "t", ["cwd"] = good,
            ["tool_input"] = new Dictionary<string, string>
            {
                ["command"] = $"*** Begin Patch\n*** Update File: {goodSkill}\n@@\n+x\n*** Update File: {stuckSkill}\n@@\n+x\n*** End Patch\n",
            },
        });

        var reply = await daemon.SendAsync(GuardCall.FromThisProcess(DydoVersion.Current, ["--post-write"], payload));

        Assert.True(reply is { Status: GuardReplyStatus.Answered, ExitCode: 0 }, $"{reply.Status}, exit {reply.ExitCode}: {reply.Stderr}");
        Assert.Contains("ran past its deadline", reply.Stderr);
        Assert.Contains("skills/grill/SKILL.md:2:", reply.Stdout);
        Assert.True(reply.Retiring, "the reply did not say the daemon retires");
        Assert.True(daemon.WaitForExit(ExitBound), $"the daemon kept serving beside the abandoned check:\n{daemon.Log}");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2395 blocker 2, DYD-2400 and DYD-2430 blocker 1, a call whose handler throws may have run and may leave the process half restored: its reply says the daemon cannot tell, never unserved, and the daemon retires")]
    public async Task AHandlerThatThrows_IsUncertain_ThenTheDaemonRetires()
    {
        var endpoint = new GuardDaemonEndpoint(NewEndpointDirectory());
        GuardCallHandler broken = (_, _) => throw new InvalidOperationException("the restore failed");
        var server = Task.Run(() => GuardDaemonServer.RunAsync(endpoint, TimeSpan.FromMinutes(1), GuardDaemonServer.DefaultStuckBudget, broken, TextWriter.Null, CancellationToken.None));
        var waited = Stopwatch.StartNew();
        while (!File.Exists(endpoint.SocketPath) && !OperatingSystem.IsWindows() && waited.Elapsed < ExitBound)
            await Task.Delay(50);

        GuardReply reply;
        await using (var connection = await endpoint.ConnectAsync(TimeSpan.FromSeconds(10)))
        {
            await GuardDaemonProtocol.WriteCallAsync(connection, GuardCall.FromThisProcess(DydoVersion.Current, ["--action", "read", "--path", "notes.txt"], ""));
            reply = await GuardDaemonProtocol.ReadReplyAsync(connection);
        }

        Assert.True(reply is { Status: GuardReplyStatus.Uncertain, Retiring: true }, $"{reply.Status}, retiring {reply.Retiring}: {reply.Stderr}");
        Assert.True(await Task.WhenAny(server, Task.Delay(ExitBound)) == server, "the daemon kept serving after a call it could not restore from");
    }

    // Each row's answers are a fresh dydo's under LANG=en_US.UTF-8 and LANG=tr_TR.UTF-8 (DYD-2402, DYD-2406):
    // en-US refuses both, tr-TR lets both through, since Turkish folds I to dotless ı.
    [Theory]
    [Trait("Job", "trap: DYD-2395 blocker 3 and DYD-2404 blocker 2, regexes that fold case in the culture they were built in were kept for the process (path patterns, and the password-store rule the source generator cannot specialise); each caller of a warm daemon matches as a fresh process in its own culture does")]
    [InlineData("--action", "read", "--path", "notes/ITEM.txt")]
    [InlineData("--command", "pass INSERT foo")]
    public async Task EachCall_MatchesInItsOwnCulture(params string[] argv)
    {
        var daemon = Serve(NewEndpointDirectory());
        await NewProjectAsync("project", "## Off-Limits\n```\nnotes/item.txt\n```\n");

        for (var turn = 0; turn < 2; turn++)
        {
            foreach (var (culture, exitCode) in new[] { ("en-US", 2), ("tr-TR", 0) })
            {
                var reply = await daemon.SendAsync(GuardCall.FromThisProcess(DydoVersion.Current, argv, "") with { Culture = culture, UiCulture = culture });
                Assert.True(reply.Status == GuardReplyStatus.Answered && reply.ExitCode == exitCode,
                    $"{culture}, turn {turn}: {reply.Status}, exit {reply.ExitCode}; a fresh process answers with exit {exitCode}: {reply.Stderr}");
            }
        }
    }

    [Fact]
    [Trait("Job", "trap: DYD-2404 blocker 4, a connection stalled mid-frame held the daemon past its idle deadline, until the 30-second read deadline")]
    public async Task AConnectionStalledMidCall_DoesNotPutOffTheIdleExit()
    {
        var daemon = Serve(NewEndpointDirectory(), "--idle-seconds", "3");
        var since = Stopwatch.StartNew();
        await using var stalled = await daemon.Endpoint.ConnectAsync(TimeSpan.FromSeconds(10));

        await stalled.WriteAsync(new byte[] { 0x10, 0x00 });
        await stalled.FlushAsync();

        Assert.True(daemon.WaitForExit(TimeSpan.FromSeconds(15)), $"still serving {since.Elapsed.TotalSeconds:0} s into a stalled call:\n{daemon.Log}");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2395 blocker 4 and DR 075 §8, one daemon per user: every process of the user finds the same endpoint whatever its temp, runtime or home directory")]
    public void ForUser_IsTheSameEndpoint_WhateverTheCallersEnvironment()
    {
        string[] names = ["TMPDIR", "TMP", "TEMP", "XDG_RUNTIME_DIR", "HOME", "LOCALAPPDATA"];
        var saved = names.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        var found = new List<string>();
        try
        {
            foreach (var caller in new[] { "sandboxed", "plain" })
            {
                var root = Path.Combine(TestDir, caller);
                Directory.CreateDirectory(root);
                foreach (var name in names)
                    Environment.SetEnvironmentVariable(name, root);

                var endpoint = GuardDaemonEndpoint.ForUser();

                Assert.False(endpoint.Directory.StartsWith(root, StringComparison.Ordinal), $"{endpoint.Directory} follows the caller's environment");
                found.Add($"{endpoint.Directory} {endpoint.PipeName}");
            }
        }
        finally
        {
            foreach (var (name, value) in saved)
                Environment.SetEnvironmentVariable(name, value);
        }

        Assert.Single(found.Distinct());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2395 blocker 6, a connection that brought no call renewed the idle deadline, so a client probing the daemon kept it alive without a call")]
    public async Task ConnectionsWithoutACall_DoNotPutOffTheIdleExit()
    {
        var daemon = Serve(NewEndpointDirectory(), "--idle-seconds", "3");
        var since = Stopwatch.StartNew();
        var probes = 0;

        while (!daemon.Process.HasExited && since.Elapsed < TimeSpan.FromSeconds(15))
        {
            try
            {
                await using var probe = await daemon.Endpoint.ConnectAsync(TimeSpan.FromSeconds(1));
                probes++;
            }
            catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException or TimeoutException)
            {
            }
            await Task.Delay(250);
        }

        Assert.True(daemon.Process.HasExited, $"still serving after {since.Elapsed.TotalSeconds:0} s of {probes} probes and no call:\n{daemon.Log}");
        Assert.True(probes >= 4, $"only {probes} probes connected");
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8, the twin of the probe trap: each served call moves the idle deadline, so a daemon in use outlives its idle spell")]
    public async Task Calls_PutOffTheIdleExit()
    {
        var daemon = Serve(NewEndpointDirectory(), "--idle-seconds", "3");
        var since = Stopwatch.StartNew();

        while (since.Elapsed < TimeSpan.FromSeconds(7))
        {
            await daemon.GuardAsync("", "--action", "read", "--path", "notes.txt");
            await Task.Delay(1000);
        }

        Assert.False(daemon.Process.HasExited, $"exited while in use:\n{daemon.Log}");
        Assert.True(daemon.WaitForExit(ExitBound), "never exited once the calls stopped");
    }
}
