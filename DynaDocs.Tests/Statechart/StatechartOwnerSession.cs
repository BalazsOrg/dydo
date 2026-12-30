namespace DynaDocs.Tests.Statechart;

using System.Diagnostics;
using DynaDocs.Services.Statechart;

internal sealed class StatechartOwnerSession : IAsyncDisposable
{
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

    public async Task<string> ErrorsAsync() => await _errors.WaitAsync(Bound);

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
