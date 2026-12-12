namespace DynaDocs.Services.Hooks.Plugins;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

/// <summary>
/// The C# class library of one hook folder, in this process (DR 075 §8). The guard daemon builds it when its sources
/// differ from its last build's (<see cref="PluginSources"/>), one build at a time, and loads each good build once its
/// sources match, unloading the one before. A call waits for builds at most one hook's budget in all, however many of
/// its hooks wait; until a build is done, or once it has failed, the library's hooks are skipped. Any other guard loads
/// the last good build and never builds. A build's state lives outside the source tree, in the project's
/// <c>&lt;dydo root&gt;/_system/.local/hook-builds/&lt;folder&gt;/</c>.
/// </summary>
[RequiresUnreferencedCode(PluginHook.LoadsCode)]
[RequiresDynamicCode(PluginHook.LoadsCode)]
internal sealed class PluginLibrary
{
    private static readonly ConcurrentDictionary<string, PluginLibrary> Libraries = new(StringComparer.Ordinal);

    // How long each call has waited for builds so far, by its payload, which every hook of the call reads.
    private static readonly ConditionalWeakTable<HookPayload, StrongBox<TimeSpan>> Waited = new();

    private readonly Lock _gate = new();
    private readonly string _folder;
    private readonly string _projectRoot;
    private readonly string _state;
    private LoadedPlugin? _loaded;
    private PluginBuild? _building;
    private PluginBuild? _failed;

    private PluginLibrary(string folder)
    {
        _folder = folder;
        _projectRoot = Path.GetDirectoryName(Path.GetDirectoryName(folder)!)!;
        _state = Path.Combine(new ConfigService().GetDydoRoot(_projectRoot), "_system", ".local", "hook-builds", Path.GetFileName(folder));
    }

    /// <param name="folder">The hook folder, <c>&lt;project&gt;/hooks/&lt;folder&gt;</c>.</param>
    public static PluginLibrary For(string folder) => Libraries.GetOrAdd(Path.GetFullPath(folder), path => new PluginLibrary(path));

    /// <summary>
    /// The library loaded from a build of its sources as they are, for <paramref name="call"/>, a hook with
    /// <paramref name="budget"/>; or, when there is none to load, why its hooks wait, worded for the agent. Throws
    /// <see cref="HookFailedException"/> when the library is broken.
    /// </summary>
    public (LoadedPlugin? Plugin, string Waiting) Ready(HookPayload call, TimeSpan budget)
    {
        var sources = PluginSources.Read(_folder, _projectRoot);
        lock (_gate)
            return PluginBuilds.Enabled ? Current(sources, Waited.GetOrCreateValue(call), budget) : LastGood(sources);
    }

    private (LoadedPlugin? Plugin, string Waiting) Current(PluginSources sources, StrongBox<TimeSpan> waited, TimeSpan budget)
    {
        while (_loaded?.Fingerprint != sources.Fingerprint)
        {
            if (_building is { } building)
            {
                if (!Finished(building, waited, budget))
                    return (null, $"is waiting for its C# library {sources.Library} to build, so the guard skipped it; it runs from the first call after the build");
                _building = null;
                if (building.Error.Result != null)
                    _failed = building;
            }
            else if (_failed is { } failed && failed.Fingerprint == sources.Fingerprint)
            {
                throw new HookFailedException($"its C# library {sources.Library} failed to build: {failed.Error.Result}");
            }
            else if (GoodBuild.Read(_state) is { } good && good.Fingerprint == sources.Fingerprint)
            {
                Load(good, sources);
            }
            else
            {
                _building = PluginBuilds.Start(sources, _state);
            }
        }

        return (_loaded, "");
    }

    // Waits for the build within what is left of the call's wait for builds.
    private static bool Finished(PluginBuild building, StrongBox<TimeSpan> waited, TimeSpan budget)
    {
        var left = budget - waited.Value;
        if (left <= TimeSpan.Zero)
            return building.Error.IsCompleted;
        var waiting = Stopwatch.StartNew();
        try
        {
            return building.Error.Wait(left);
        }
        finally
        {
            waited.Value += waiting.Elapsed;
        }
    }

    private (LoadedPlugin? Plugin, string Waiting) LastGood(PluginSources sources)
    {
        if (GoodBuild.Read(_state) is not { } good)
            return (null, $"has no build of its C# library {sources.Library} yet, so the guard skipped it; the guard daemon builds it");
        if (_loaded?.Build != good.Build)
            Load(good, sources);
        return (_loaded, "");
    }

    private void Load(GoodBuild good, PluginSources sources)
    {
        var loaded = LoadedPlugin.Load(good, PluginBuilds.OutputOf(_state, good.Build), sources.Library);
        var previous = _loaded;
        _loaded = loaded;
        previous?.Unload();
        if (PluginBuilds.Enabled)
            PluginBuilds.RemoveAllBut(_state, good.Build);
    }
}
