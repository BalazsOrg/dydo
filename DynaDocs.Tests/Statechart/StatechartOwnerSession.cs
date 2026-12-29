namespace DynaDocs.Tests.Statechart;

using System.Diagnostics;
using DynaDocs.Services.Statechart;

/// <summary>
/// Plays dydo's public process and, after the handoff, the checking runtime, against a real independent
/// owner: the built dydo in its private <c>__statechart-posix-owner</c> mode, over its control channel.
/// The channel's socket lies in this process's temp folder, which the owner rows point into their sandbox.
/// </summary>
internal sealed class StatechartOwnerSession : IAsyncDisposable
{
    // Bounded only so a wrong owner, which keeps waiting for the next frame, fails the row instead of hanging the run.
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
    private readonly PosixStatechartChannel _channel;
    private readonly Task<string> _errors;
    private readonly StatechartSandbox _sandbox;
    private bool _closed;

    private StatechartOwnerSession(StatechartSandbox sandbox, PosixStatechartChannel channel, Process owner, string name, string nonce, int group)
    {
        _sandbox = sandbox;
        _channel = channel;
        Owner = owner;
        Name = name;
        Nonce = nonce;
        Group = group;
        _errors = owner.StandardError.ReadToEndAsync();
    }

    public Process Owner { get; }
    public string Name { get; }
    public string Nonce { get; }
    public int Group { get; }
    public string Stage { get; private set; } = "";
    public string Temp { get; private set; } = "";

    /// <param name="sandbox">The row the owner's scratch must lie in.</param>
    /// <param name="start">Builds the private-mode launch from its arguments, under the row's variables.</param>
    /// <param name="scratch">The parent, state and temp folder the owner reserves scratch and journals in.</param>
    /// <param name="stage">The parent folder instead of <paramref name="scratch"/>, for a row that gives one it cannot use.</param>
    /// <param name="temp">The temp folder instead of <paramref name="scratch"/>, for the same.</param>
    public static async Task<StatechartOwnerSession> StartAsync(StatechartSandbox sandbox, Func<string[], ProcessStartInfo> start, string scratch,
        bool npmLifetime = false, string? stage = null, string? temp = null)
    {
        var name = "statechart-" + Guid.NewGuid().ToString("N");
        var nonce = Guid.NewGuid().ToString("N");
        var channel = PosixStatechartChannel.Listen(name);
        var launch = start(["__statechart-posix-owner", name, nonce, stage ?? scratch, scratch, temp ?? scratch]);
        if (npmLifetime) launch.Environment["DYDO_STATECHART_NPM_LIFETIME"] = "1";
        var owner = Process.Start(launch)!;
        await channel.AcceptAsync();
        var ready = (await channel.ReadAsync())!.Split(':');
        Assert.Equal(["ready", "1", nonce], ready[..3]);
        return new StatechartOwnerSession(sandbox, channel, owner, name, nonce, int.Parse(ready[3]));
    }

    public async Task<string?> SendAsync(string frame)
    {
        await _channel.SendAsync(frame);
        return await _channel.ReadAsync();
    }

    /// <summary>Reserves the stage and temp scratch without registering them.</summary>
    public async Task ReserveAsync()
    {
        var created = (await SendAsync("reserve:" + Nonce))!.Split(':');
        Stage = _sandbox.Inside(StatechartCleanup.Decode(created[1]));
        Temp = _sandbox.Inside(StatechartCleanup.Decode(created[2]));
    }

    public async Task RegisterAsync()
    {
        await ReserveAsync();
        await SendAsync("register:" + Nonce);
    }

    /// <summary>Ends control, as a lost parent does, and waits for the owner to settle.</summary>
    public async Task<int> CloseAsync()
    {
        CloseControl();
        return await ExitAsync();
    }

    public async Task<int> ExitAsync()
    {
        await Owner.WaitForExitAsync().WaitAsync(Bound);
        await _errors;
        return Owner.ExitCode;
    }

    /// <summary>What the owner printed to stderr, once it has ended.</summary>
    public async Task<string> ErrorsAsync() => await _errors.WaitAsync(Bound);

    // Control EOF settles an owner a failed assertion left running.
    public async ValueTask DisposeAsync()
    {
        CloseControl();
        if (!Owner.WaitForExit(Bound)) Owner.Kill(entireProcessTree: true);
        await Owner.WaitForExitAsync();
        await _errors;
        Owner.Dispose();
    }

    private void CloseControl()
    {
        if (_closed) return;
        _closed = true;
        _channel.Dispose();
    }
}
