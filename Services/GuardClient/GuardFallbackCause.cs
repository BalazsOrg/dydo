namespace DynaDocs.Services.GuardClient;

/// <summary>Why the client ran the guard itself rather than the daemon.</summary>
public enum GuardFallbackCause
{
    /// <summary>No daemon answered, and none could be started: the start failed, or the daemon exited without serving.</summary>
    Unreachable,

    /// <summary>No daemon took the call within the startup budget.</summary>
    StartTimeout,

    /// <summary>The daemon took the call and gave no reply within the reply budget.</summary>
    ReplyTimeout,

    /// <summary>The daemon could not run the call, and said so.</summary>
    Unserved,

    /// <summary>The connection broke before the daemon's reply, and again on a new daemon.</summary>
    Lost,

    /// <summary>The daemon refused this client's dydo version, and so did the one started in its place.</summary>
    VersionRefused,
}
