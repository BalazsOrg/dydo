namespace DynaDocs.Services.GuardClient;

/// <summary>
/// A daemon's answer to a liveness probe, given outside its call queue: whether it retires, and so takes no more calls,
/// and how long it has been on the call it serves, null when it serves none.
/// </summary>
public sealed record GuardDaemonStatus(bool Retiring, TimeSpan? BusyFor);
