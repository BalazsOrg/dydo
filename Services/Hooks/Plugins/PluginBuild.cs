namespace DynaDocs.Services.Hooks.Plugins;

/// <summary>
/// A build of a library's sources as <see cref="Fingerprint"/> found them, on the library's build worker.
/// <see cref="Done"/> completes when it ends: with the build loaded, and already recorded as the library's good build,
/// or with why it failed, worded for the agent.
/// </summary>
internal sealed record PluginBuild(string Fingerprint, Task<(LoadedPlugin? Plugin, string? Failure)> Done);
