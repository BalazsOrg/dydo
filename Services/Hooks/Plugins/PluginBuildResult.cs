namespace DynaDocs.Services.Hooks.Plugins;

/// <summary>
/// How a build ended: <see cref="Built"/>, the build in its output folder, when it succeeded; else <see cref="Error"/>,
/// what went wrong, its first compiler error when it has one.
/// </summary>
internal sealed record PluginBuildResult(GoodBuild? Built, string? Error);
