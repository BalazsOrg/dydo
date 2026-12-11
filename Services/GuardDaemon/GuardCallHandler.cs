namespace DynaDocs.Services.GuardDaemon;

using DynaDocs.Services.GuardClient;

/// <summary>
/// Answers one guard call. The daemon runs one at a time. When the call runs past the stuck budget, the daemon gives
/// it up and retires: <paramref name="abandoned"/> is cancelled, and the handler stops the work the call started, such
/// as its hooks' processes.
/// </summary>
public delegate Task<GuardOutcome> GuardCallHandler(GuardCall call, CancellationToken abandoned);
