namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveRemoteCallTests : LiveGitHubCaseBase
{
    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("nothing held the time limit on the question archive branch and archive worktree ask first, or that ssh and its helpers end with git")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-4682, nothing held the time limit on the question archive branch and archive worktree ask first, or that ssh and its helpers end with git")]
    public async Task ASilentRemote_IsRefused_AndNothingIsLeftRunning(bool worktree)
    {
        var (_, tree) = LiveTopic(worktree);
        var before = State();
        var silent = SilentSsh();
        var limit = RemoteGit.AnswerLimit;
        RemoteGit.AnswerLimit = TimeSpan.FromSeconds(1);
        CommandResult result;
        try
        {
            Git("config", "core.sshCommand", silent);
            result = await DydoAsync(["archive", .. Target(tree)]);
        }
        finally
        {
            RemoteGit.AnswerLimit = limit;
        }

        result.AssertExitCode(2);
        Assert.Contains("archive: origin did not answer: no answer within 1 s; nothing was changed", result.Stdout);
        Assert.Equal(before, State());
        var left = Array.ConvertAll(File.ReadAllLines(silent + ".pids"), int.Parse);
        Assert.NotEmpty(left);
        Assert.True(SpinWait.SpinUntil(() => !left.Any(Runs), TimeSpan.FromSeconds(10)), "what git started for ssh is still running");
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("nothing held the time limit on the fetch of archive branch")]
    [Trait("Job", "trap: DYD-4682, nothing held the time limit on the fetch of archive branch")]
    public async Task ARemoteThatFallsSilentBeforeTheFetch_EndsTheRun()
    {
        var (tip, _) = LiveTopic();
        var limit = RemoteGit.TransferLimit;
        RemoteGit.TransferLimit = TimeSpan.FromSeconds(1);
        CommandResult result;
        try
        {
            result = await RunAsync("before-fetch", () => Git("config", "core.sshCommand", SilentSsh()), Target(null));
        }
        finally
        {
            RemoteGit.TransferLimit = limit;
        }

        result.AssertExitCode(2);
        Assert.Contains("archive: git fetch origin failed: no answer within 1 s", result.Stdout);
        AssertLocalKept(tip, null);
        Assert.Equal(tip, RemoteTopic());
        Assert.Empty(ArchiveIds());
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("nothing held the time limit on the question restore --remote asks")]
    [Trait("Job", "trap: DYD-4714, nothing held the time limit on the question restore --remote asks")]
    public async Task ASilentRemote_EndsARestoreToo()
    {
        LiveTopic();
        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();
        var before = State();
        var limit = RemoteGit.AnswerLimit;
        RemoteGit.AnswerLimit = TimeSpan.FromSeconds(1);
        CommandResult result;
        try
        {
            Git("config", "core.sshCommand", SilentSsh());
            result = await DydoAsync("archive", "restore", Assert.Single(ArchiveIds()), "--remote");
        }
        finally
        {
            RemoteGit.AnswerLimit = limit;
        }

        result.AssertExitCode(2);
        Assert.Contains("archive: origin did not answer: no answer within 1 s", result.Stdout);
        Assert.Equal(before, State());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("nothing held that every call to a remote, the leased push and the ones of restore included, tells ssh not to ask")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-4682, nothing held that every call to a remote, the leased push and the ones of restore included, tells ssh not to ask")]
    public async Task EveryCall_TellsSshNotToAsk(bool worktree)
    {
        var (_, tree) = LiveTopic(worktree);
        var log = Path.Combine(Host.Scratch, "options.log");
        var ssh = Script("ssh", $"printf '%s ' \"$@\" >> '{log}'\necho >> '{log}'\nwhile [ \"$1\" = -o ]; do shift 2; done\nexec '{Host.FakeSsh}' \"$@\"\n");
        Git("config", "core.sshCommand", ssh);
        Git("config", "ssh.variant", "auto");

        (await DydoAsync(["archive", .. Target(tree)])).AssertSuccess();
        (await DydoAsync("archive", "restore", Assert.Single(ArchiveIds()), "--remote")).AssertSuccess();

        var calls = File.ReadAllLines(log);
        Assert.Equal(2, calls.Count(call => call.Contains("git-receive-pack", StringComparison.Ordinal)));
        Assert.All(calls, call => Assert.Contains("-o BatchMode=yes", call));
    }

    private string SilentSsh() => Script("silent", $"echo $$ >> '{Path.Combine(Host.Scratch, "silent.pids")}'\nexec /bin/sleep 60\n");

    private string Script(string name, string body)
    {
        var path = Path.Combine(Host.Scratch, name);
        File.WriteAllText(path, "#!/bin/sh\n" + body);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private static bool Runs(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
