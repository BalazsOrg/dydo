namespace DynaDocs.Services.Hooks;

/// <summary>A broken hook, with what went wrong worded for its author. The guard skips it with a notice (DR 075 §7).</summary>
public sealed class HookFailedException(string reason) : Exception(reason);
