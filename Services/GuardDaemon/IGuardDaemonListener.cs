namespace DynaDocs.Services.GuardDaemon;

internal interface IGuardDaemonListener : IDisposable
{
    Task<Stream> AcceptAsync(CancellationToken cancel);
}
