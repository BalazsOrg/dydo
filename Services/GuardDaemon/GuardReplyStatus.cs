namespace DynaDocs.Services.GuardDaemon;

public enum GuardReplyStatus : byte
{
    /// <summary>The guard ran; the exit code, stdout and stderr are its own.</summary>
    Answered = 0,

    /// <summary>The client is another dydo version. The daemon has exited; start the current one.</summary>
    VersionMismatch = 1,

    /// <summary>The daemon could not run this call; the client runs the guard itself.</summary>
    Unserved = 2,
}
