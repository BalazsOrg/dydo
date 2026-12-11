namespace DynaDocs.Services.GuardDaemon;

using DynaDocs.Services.GuardClient;

/// <summary>Answers one guard call. The daemon runs one at a time.</summary>
public delegate Task<GuardOutcome> GuardCallHandler(GuardCall call);
