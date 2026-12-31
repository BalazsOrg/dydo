namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;
using DynaDocs.Tests.Machine.Clean;
using Dytest.TestTags;
using static DynaDocs.Tests.Machine.Clean.CleanCase;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveSilentRemoteTests : IDisposable
{
    private readonly (TimeSpan Answer, TimeSpan Transfer) _limits = (RemoteGit.AnswerLimit, RemoteGit.TransferLimit);
    private readonly CleanCase _case;

    public ArchiveSilentRemoteTests()
    {
        Skip.If(OperatingSystem.IsWindows(), "The remotes and the ssh of these cases are Unix shell scripts.");
        _case = new CleanCase();
    }

    public void Dispose()
    {
        (RemoteGit.AnswerLimit, RemoteGit.TransferLimit) = _limits;
        _case?.Dispose();
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("archive clean waited for a remote that never answers for as long as the system would")]
    [InlineData("origin's answer", "origin did not answer (no answer within 1 s)")]
    [InlineData("origin's fetch", "git fetch origin failed: no answer within 1 s")]
    [InlineData("another remote", "it may be the default branch of upstream, which did not answer (no answer within 1 s)")]
    [Trait("Job", "trap: DYD-4015, archive clean waited for a remote that never answers for as long as the system would")]
    public void ASilentRemote_EndsTheWait_AndTheBranchStays(string silent, string reason)
    {
        Limit();
        var tree = _case.AddWorktree("feature");
        if (silent == "another remote")
        {
            Git(_case.Main, "remote", "add", "upstream", _case.Origin);
            Git(_case.Main, "config", "remote.upstream.uploadpack", Silent(after: 0));
        }
        else
        {
            Git(_case.Main, "config", "remote.origin.uploadpack", Silent(after: silent == "origin's fetch" ? 1 : 0));
        }

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 0, stdout);
        Assert.Contains($"branch feature kept ({reason}", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("feature"));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("a clone inside whose remote never answers cost 135 s for each worktree")]
    [InlineData(0)]
    [InlineData(1)]
    [Trait("Job", "trap: DYD-4015, a clone inside whose remote never answers cost 135 s for each worktree")]
    public void ASilentRemoteOfAClone_EndsTheWait_AndTheWorktreeStays(int answers)
    {
        Limit();
        var tree = _case.AddWorktree("feature");
        var clone = Path.Combine(tree, "dependency");
        Git(_case.Root, "clone", "-q", _case.Origin, clone);
        CommitFile(_case.Main, "next.txt", "next\n");
        Git(_case.Main, "push", "-q", "origin", "master");
        Git(clone, "config", "remote.origin.uploadpack", Silent(answers));

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 2, stdout);
        Assert.Contains("could not be compared with its remote origin (no answer within 1 s); run this again when it answers", LineFor(stdout, tree));
        Assert.True(Directory.Exists(clone));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("ssh asked for a passphrase or a host key in the middle of a clean; twin: the user's own command stays, and a wrapper that may take no options gets none")]
    [InlineData(null, null, "ssh|-o|BatchMode=yes|")]
    [InlineData("core.sshCommand", "ssh -i 'my key'", "ssh|-i|my key|-o|BatchMode=yes|")]
    [InlineData("GIT_SSH_COMMAND", "ssh -p 2222", "ssh|-p|2222|-o|BatchMode=yes|")]
    [InlineData("GIT_SSH", "{bin}/ssh", "ssh|-o|BatchMode=yes|")]
    [InlineData("core.sshCommand", "{bin}/own-wrapper", "own-wrapper|")]
    [Trait("Job", "trap: DYD-4015, ssh asked for a passphrase or a host key in the middle of a clean; twin: the user's own command stays, and a wrapper that may take no options gets none")]
    public void Ssh_IsToldNotToAsk(string? setting, string? value, string expected)
    {
        var (bin, log) = StandInSsh();
        value = value?.Replace("{bin}", bin, StringComparison.Ordinal);
        var inherited = setting?.StartsWith("GIT_", StringComparison.Ordinal) == true;
        if (inherited)
            _case.Machine.Set(setting!, value);
        else if (setting != null)
            Git(_case.Main, "config", setting, value!);
        Git(_case.Main, "remote", "set-url", "origin", "git@example.invalid:owner/repo.git");

        _case.Clean("--dry-run", _case.AddWorktree("feature"));

        Assert.StartsWith(expected, File.ReadAllLines(log)[0]);
        Assert.Equal(expected.Contains("BatchMode", StringComparison.Ordinal), File.ReadAllLines(log)[0].Contains("BatchMode", StringComparison.Ordinal));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("the ssh command told not to ask replaced the user's own for a submodule that is not checked out")]
    [Trait("Job", "trap: DYD-4015, the ssh command told not to ask replaced the user's own for a submodule that is not checked out")]
    public void TheUsersSshCommand_CountsForASubmoduleThatIsNotCheckedOut()
    {
        var (_, log) = StandInSsh();
        var tree = _case.AddWorktree("feature");
        var kept = Git(_case.AddSubmodule(tree), "rev-parse", "--absolute-git-dir").Text.Trim();
        Directory.Delete(Path.Combine(tree, "lib"), recursive: true);
        File.AppendAllText(_case.Machine.GlobalConfig, "[core]\n\tsshCommand = ssh -i mine\n");
        Git(_case.Main, "config", "--file", Path.Combine(kept, "config"), "remote.origin.url", "git@example.invalid:owner/lib.git");

        var (code, stdout, _) = _case.Clean(tree);

        Assert.True(code == 2, stdout);
        Assert.StartsWith("ssh|-i|mine|-o|BatchMode=yes|", Assert.Single(File.ReadAllLines(log)));
    }

    private (string Bin, string Log) StandInSsh()
    {
        var bin = Directory.CreateDirectory(Path.Combine(_case.Root, "bin")).FullName;
        var log = Path.Combine(_case.Root, "ssh.log");
        foreach (var name in new[] { "ssh", "own-wrapper" })
            Script(Path.Combine(bin, name), $"#!/bin/sh\n[ \"$1\" = -G ] && exit 1\nprintf '%s|' \"${{0##*/}}\" \"$@\" >> '{log}'\necho >> '{log}'\nexit 1\n");
        _case.Machine.Set("PATH", bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        return (bin, log);
    }

    private static void Limit() => RemoteGit.AnswerLimit = RemoteGit.TransferLimit = TimeSpan.FromSeconds(1);

    private string Silent(int after)
    {
        var script = Path.Combine(_case.Root, "silent.sh");
        var served = string.Concat(Enumerable.Range(1, after).Select(call => $"mkdir '{script}.{call}' 2>/dev/null && exec git-upload-pack \"$@\"\n"));
        Script(script, $"#!/bin/sh\n{served}exec sleep 60\n");
        return script;
    }

    private static void Script(string path, string text)
    {
        File.WriteAllText(path, text);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
