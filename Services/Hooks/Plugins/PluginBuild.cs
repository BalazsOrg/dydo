namespace DynaDocs.Services.Hooks.Plugins;

/// <summary>
/// A finished build of a library, on the library's build worker: <see cref="Plugin"/>, the build loaded and already
/// recorded as the library's good build, or <see cref="Failure"/>, why it failed, worded for the agent. Either way
/// <see cref="Inputs"/> are the files MSBuild read for it, and <see cref="Fingerprint"/> the fingerprint of the sources it
/// was built from, <see cref="PluginSources.Unsettled"/> when they changed while it ran.
/// </summary>
internal sealed record PluginBuild(LoadedPlugin? Plugin, string? Failure, string Fingerprint, IReadOnlyList<string> Inputs);
