namespace DynaDocs.Services.GuardDaemon;

using DynaDocs.Services.GuardClient;

/// <summary>
/// A handled call: the reply for the client, and whether the daemon must retire once it is sent,
/// because the call left the process in a state no other call may meet, such as work still running.
/// </summary>
public sealed record GuardOutcome(GuardReply Reply, bool Retire = false);
