namespace DynaDocs.Services.Hooks.Plugins;

/// <summary>
/// How the build <see cref="Build"/> ended: <see cref="Assembly"/>, the library's assembly in its output folder, when it
/// succeeded; else <see cref="Error"/>, what went wrong, its first compiler error when it has one. <see cref="Read"/> is
/// each file MSBuild read for it, by its full path, as the hash of its content when it read it; null when the build
/// recorded none.
/// </summary>
internal sealed record PluginBuildResult(string Build, string? Assembly, string? Error, IReadOnlyDictionary<string, string>? Read);
