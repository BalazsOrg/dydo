namespace DynaDocs.Services.GuardClient;

/// <summary>
/// Runs the full guard for a call the daemon could not answer, and returns its answer: an exec of
/// <c>dydo guard</c>, or the guard's entry in the client's own process. A fallback that cannot run the
/// guard at all throws, and the client refuses the call.
/// </summary>
public delegate Task<GuardAnswer> GuardFallback(GuardCall call);
