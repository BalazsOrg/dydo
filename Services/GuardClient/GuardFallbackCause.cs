namespace DynaDocs.Services.GuardClient;

/// <summary>
/// Why the daemon did not answer a call. Every cause but <see cref="Uncertain"/> leaves the call certainly unrun, so the
/// client runs the guard itself.
/// </summary>
public enum GuardFallbackCause
{
    /// <summary>No daemon answered, and none could be started: the start failed, or the daemon exited without serving.</summary>
    Unreachable,

    /// <summary>No daemon took the call within the startup budget.</summary>
    StartTimeout,

    /// <summary>The daemon did not read the whole call within the reply budget.</summary>
    ReplyTimeout,

    /// <summary>The daemon could not run the call, and said so.</summary>
    Unserved,

    /// <summary>The connection broke before the call was sent whole, and again on a new daemon.</summary>
    Lost,

    /// <summary>The daemon refused this client's dydo version, and so did the one started in its place.</summary>
    VersionRefused,

    /// <summary>The daemon had been on another call past the queue budget, so the call was never sent to it.</summary>
    Busy,

    /// <summary>
    /// The daemon held the endpoint and took its liveness probe, but gave no answer within the probe budget, frozen or
    /// starved, so the call was never sent to it.
    /// </summary>
    Unresponsive,

    /// <summary>
    /// The call was sent whole and no answer came: the connection broke, the reply was unreadable or said the daemon
    /// could not tell, or the reply budget ran out. The daemon may have run it, so it is run no more: the client refuses
    /// it, loudly.
    /// </summary>
    Uncertain,
}
