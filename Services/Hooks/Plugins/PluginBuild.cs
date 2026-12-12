namespace DynaDocs.Services.Hooks.Plugins;

/// <summary>A build of a library's sources as <see cref="Fingerprint"/> found them; <see cref="Result"/> completes when it ends.</summary>
internal sealed record PluginBuild(string Fingerprint, Task<PluginBuildResult> Result);
