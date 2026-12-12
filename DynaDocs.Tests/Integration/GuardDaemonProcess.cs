namespace DynaDocs.Tests.Integration;

using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;
using DynaDocs.Utils;

/// <summary>
/// A real guard daemon, <c>dotnet dydo.dll guard daemon</c>, built with this test assembly and serving
/// an endpoint of its own in <see cref="Directory"/>, so no test meets the user's daemon. Disposing it
/// kills the process and removes the directory.
/// </summary>
public sealed class GuardDaemonProcess : IDisposable
{
    private static readonly TimeSpan StartBound = TimeSpan.FromSeconds(60);

    private readonly StringBuilder _log = new();
    private readonly TaskCompletionSource<bool> _serving = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private GuardDaemonProcess(string directory, string[] options, bool asTheTool = false)
    {
        Directory = directory;
        Endpoint = new GuardDaemonEndpoint(directory);
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetTempPath(),
        };
        string[] dydo = asTheTool ? ["exec", "--runtimeconfig", WriteToolRuntimeConfig(directory), DllPath] : [DllPath];
        foreach (var argument in (string[])[.. dydo, "guard", "daemon", "--dir", directory, .. options])
            start.ArgumentList.Add(argument);

        Process = new Process { StartInfo = start, EnableRaisingEvents = true };
        Process.ErrorDataReceived += (_, line) => Record(line.Data);
        Process.OutputDataReceived += (_, line) => Record(line.Data);
        Process.Exited += (_, _) => _serving.TrySetResult(false);
        Process.Start();
        Process.BeginErrorReadLine();
        Process.BeginOutputReadLine();
    }

    public string Directory { get; }

    public GuardDaemonEndpoint Endpoint { get; }

    public Process Process { get; }

    public string Log
    {
        get
        {
            lock (_log)
                return _log.ToString();
        }
    }

    // The dydo built beside this assembly, so the daemon runs the code under test.
    public static string DllPath => Path.Combine(AppContext.BaseDirectory, "dydo.dll");

    /// <summary>Starts a daemon in <paramref name="directory"/> and returns at once.</summary>
    public static GuardDaemonProcess Start(string directory, params string[] options) => new(directory, options);

    /// <summary>Starts a daemon in a new folder under <paramref name="parent"/> and waits until it serves.</summary>
    public static GuardDaemonProcess StartServing(string parent, params string[] options) =>
        Serving(new GuardDaemonProcess(NewFolder(parent), options));

    /// <summary>
    /// <see cref="StartServing"/>, with the runtime settings of the packed dydo tool, which run C# hook plugins. The
    /// dydo built beside this assembly carries the switches its PublishAot setting adds, dynamic code off among them,
    /// as the AOT dydo has it; the tool is packed with PublishAot off and carries none of them.
    /// </summary>
    public static GuardDaemonProcess StartServingAsTheTool(string parent, params string[] options) =>
        Serving(new GuardDaemonProcess(NewFolder(parent), options, asTheTool: true));

    private static GuardDaemonProcess Serving(GuardDaemonProcess daemon)
    {
        if (!daemon.WaitServing())
        {
            daemon.Dispose();
            throw new InvalidOperationException($"The guard daemon did not start serving:\n{daemon.Log}");
        }
        return daemon;
    }

    private static string WriteToolRuntimeConfig(string directory)
    {
        var config = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dydo.runtimeconfig.json")))!;
        config["runtimeOptions"]!.AsObject().Remove("configProperties");
        var path = Path.Combine(directory, "dydo.tool.runtimeconfig.json");
        File.WriteAllText(path, config.ToJsonString());
        return path;
    }

    /// <summary>True once the daemon serves; false when it exited first.</summary>
    public bool WaitServing() =>
        _serving.Task.Wait(StartBound) ? _serving.Task.Result : throw new TimeoutException($"No word from the guard daemon:\n{Log}");

    public bool WaitForExit(TimeSpan bound) => Process.WaitForExit(bound);

    public async Task<GuardReply> SendAsync(GuardCall call)
    {
        await using var connection = await Endpoint.ConnectAsync(TimeSpan.FromSeconds(10));
        return await ExchangeAsync(connection, call);
    }

    /// <summary>Sends <paramref name="call"/> on an open connection and reads the reply.</summary>
    public static async Task<GuardReply> ExchangeAsync(Stream connection, GuardCall call)
    {
        await GuardDaemonProtocol.WriteCallAsync(connection, call);
        return await GuardDaemonProtocol.ReadReplyAsync(connection);
    }

    /// <summary><c>dydo guard &lt;argv&gt;</c> answered by the daemon, from this process's directory and environment.</summary>
    public async Task<CommandResult> GuardAsync(string stdin, params string[] argv)
    {
        var reply = await SendAsync(GuardCall.FromThisProcess(DydoVersion.Current, argv, stdin));
        Assert.True(reply.Status == GuardReplyStatus.Answered, $"The guard daemon answered {reply.Status}: {reply.Stderr}\n{Log}");
        return new CommandResult(reply.ExitCode, reply.Stdout, reply.Stderr);
    }

    public void Dispose()
    {
        try
        {
            if (!Process.HasExited)
                Process.Kill(entireProcessTree: true);
            Process.WaitForExit(10_000);
        }
        catch (InvalidOperationException)
        {
            // It never started, or is already gone.
        }

        Process.Dispose();
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static string NewFolder(string parent)
    {
        var folder = Path.Combine(parent, "dydo-gd-" + Guid.NewGuid().ToString("N")[..8]);
        System.IO.Directory.CreateDirectory(folder);
        return folder;
    }

    private void Record(string? line)
    {
        if (line == null)
            return;
        lock (_log)
            _log.AppendLine(line);
        if (line.Contains(": serving ", StringComparison.Ordinal))
            _serving.TrySetResult(true);
    }
}
