namespace DynaDocs.Services.Hooks.Plugins;

/// <summary>
/// A build of a library's sources as <see cref="Fingerprint"/> found them. <see cref="Error"/> completes when the build
/// ends: with null for a good build, recorded as the library's <see cref="GoodBuild"/>; else with what went wrong, its
/// first compiler error when it has one.
/// </summary>
internal sealed record PluginBuild(string Fingerprint, Task<string?> Error);
