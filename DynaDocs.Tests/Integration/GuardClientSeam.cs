namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using DynaDocs.Services.GuardClient;
using DynaDocs.Tests.Integration.GuardHook;
using DynaDocs.Utils;

/// <summary>
/// The test seam of the guard client (DYD-2424): with <c>DYDO_TEST_GUARD_VIA_CLIENT=1</c>, every guard and guard lift call
/// a test makes through <see cref="IntegrationTestBase"/> goes through the client core in this process, to a real daemon
/// over its real endpoint, which the client starts itself whenever none serves. Running the guard tests this way and
/// comparing them with a direct run is the client's parity proof, so a call the client answers by falling back fails its
/// test. The calls <see cref="GuardDaemonSeam"/> keeps in this process stay in it here too, and so does every lift
/// <c>GuardHookLiftTests</c> makes, a file over the size limit this seam leaves alone; the guard calls that judge each
/// lift go through the client, and <c>GuardLiftCommandTests</c> sends <c>guard lift</c> through it.
/// </summary>
public static class GuardClientSeam
{
    private static readonly GuardClientBudgets Patient = new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(120));
    private static readonly Lock Gate = new();
    private static readonly List<Process> Started = [];
    private static GuardClient? _client;

    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("DYDO_TEST_GUARD_VIA_CLIENT") == "1";

    public static async Task<CommandResult> GuardAsync(string stdin, string[] argv)
    {
        var result = await Client().AnswerAsync(GuardCall.FromThisProcess(DydoVersion.Current, argv, stdin));
        Assert.True(result.Unanswered == null, $"The guard daemon did not answer: {result.Unanswered}");
        return new CommandResult(result.Answer.ExitCode, result.Answer.Stdout, result.Answer.Stderr);
    }

    private static GuardClient Client()
    {
        lock (Gate)
        {
            if (_client != null)
                return _client;
            var directory = Path.Combine(FixtureRoot.Path, "dydo-gc-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(directory);
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Stop(directory);
            string[] daemon = [GuardDaemonProcess.DllPath, "guard", "daemon", "--dir", directory, "--idle-seconds", "300"];
            _client = new GuardClient(new GuardDaemonEndpoint(directory), () => Track(GuardDaemonLaunch.Start("dotnet", daemon)),
                _ => throw new InvalidOperationException("the parity run takes no fallback"), Patient);
            return _client;
        }
    }

    private static GuardDaemonLaunch Track(GuardDaemonLaunch launch)
    {
        lock (Gate)
            Started.Add(launch.Process);
        return launch;
    }

    private static void Stop(string directory)
    {
        lock (Gate)
        {
            foreach (var daemon in Started.Where(daemon => !daemon.HasExited))
                daemon.Kill(entireProcessTree: true);
        }

        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
