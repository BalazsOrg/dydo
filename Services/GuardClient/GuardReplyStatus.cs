namespace DynaDocs.Services.GuardClient;

/// <summary>
/// What a reply says of its call. Only <see cref="VersionMismatch"/> and <see cref="Unserved"/> say the guard did not
/// run it; a client reads any status it does not know as <see cref="Uncertain"/>.
/// </summary>
public enum GuardReplyStatus : byte
{
    /// <summary>The guard ran; the exit code, stdout and stderr are its own.</summary>
    Answered = 0,

    /// <summary>The client is another dydo version. The daemon has exited; start the current one.</summary>
    VersionMismatch = 1,

    /// <summary>The daemon did not run this call, and could not; the client runs the guard itself.</summary>
    Unserved = 2,

    /// <summary>
    /// The daemon may have run the call, and has no answer for it: the guard threw, the process could not be restored
    /// after it, or the call ran past the stuck budget. The client runs it no more, and refuses or reports it once.
    /// </summary>
    Uncertain = 3,
}
