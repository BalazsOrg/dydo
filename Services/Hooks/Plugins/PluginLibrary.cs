namespace DynaDocs.Services.Hooks.Plugins;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

/// <summary>
/// The C# class library of one hook folder, in this process (DR 075 §8). The guard daemon builds it when its build's
/// inputs differ from its last build's (<see cref="PluginSources"/>), one build at a time, on a worker of its own. The
/// worker loads a good build, which proves it loads, and records it as the library's good build at once, so a daemon
/// that exits before a call takes the build leaves it to the next. A call takes a finished build once its inputs match,
/// unloading the one before. A call waits for builds at most one hook's budget in all, however many of its hooks wait;
/// until a build is done, or once it has failed, the library's hooks are skipped. A failed build, or one that did not
/// load, is built again on a later call, at once and then after a backoff that doubles from 15 s to 5 minutes, so a
/// cause outside its inputs, such as a restore outage, clears without an edit. Any other guard loads the recorded good
/// build, whatever the sources are now, and never builds. A build's state lives outside the source tree, in the
/// project's <c>&lt;dydo root&gt;/_system/.local/hook-builds/&lt;folder&gt;/</c>.
/// </summary>
[RequiresUnreferencedCode(PluginHook.LoadsCode)]
[RequiresDynamicCode(PluginHook.LoadsCode)]
internal sealed class PluginLibrary
{
    private static readonly ConcurrentDictionary<string, PluginLibrary> Libraries = new(StringComparer.Ordinal);

    // Each call, by its payload, which every hook of the call reads: how long it has waited for builds so far.
    private static readonly ConditionalWeakTable<HookPayload, StrongBox<TimeSpan>> Calls = new();

    private readonly Lock _gate = new();
    private readonly string _folder;
    private readonly string _projectRoot;
    private readonly string _state;
    private LoadedPlugin? _loaded;
    private PluginBuild? _building;
    private Failure? _failed;

    private PluginLibrary(string folder)
    {
        _folder = folder;
        _projectRoot = Path.GetDirectoryName(Path.GetDirectoryName(folder)!)!;
        // Normalized, so the build's own paths compare with it whatever the dydo root is written as, ./dydo included.
        _state = Path.GetFullPath(Path.Combine(new ConfigService().GetDydoRoot(_projectRoot), "_system", ".local", "hook-builds", Path.GetFileName(folder)));
    }

    /// <param name="folder">The hook folder, <c>&lt;project&gt;/hooks/&lt;folder&gt;</c>.</param>
    public static PluginLibrary For(string folder) => Libraries.GetOrAdd(Path.GetFullPath(folder), path => new PluginLibrary(path));

    /// <summary>
    /// The library loaded from a build of its inputs as they are, for <paramref name="call"/>, a hook with
    /// <paramref name="budget"/>; or, when there is none to load, why its hooks wait, worded for the agent. Throws
    /// <see cref="HookFailedException"/> when the library is broken.
    /// </summary>
    public (LoadedPlugin? Plugin, string Waiting) Ready(HookPayload call, TimeSpan budget)
    {
        lock (_gate)
            return PluginBuilds.Enabled ? Current(PluginSources.Read(_folder, _projectRoot), Calls.GetOrCreateValue(call), budget) : LastGood();
    }

    private (LoadedPlugin? Plugin, string Waiting) Current(PluginSources sources, StrongBox<TimeSpan> call, TimeSpan budget)
    {
        while (_loaded?.Fingerprint != sources.Fingerprint)
        {
            if (_building is { } building)
            {
                if (!Finished(building, call, budget))
                    return (null, $"is waiting for its C# library {sources.Library} to build, so the guard skipped it; it runs from the first call after the build");
                _building = null;
                var (plugin, failure) = building.Done.Result;
                if (plugin != null)
                    Take(plugin);
                else
                    Fail(building.Fingerprint, failure!, call);
            }
            else if (_failed is { } failed && failed.Fingerprint == sources.Fingerprint)
            {
                if (!failed.DueAgain(call))
                    throw new HookFailedException(failed.Reason);
                _building = Start(sources);
            }
            else if (GoodBuild.Read(_state) is { } good && good.Fingerprint == sources.Fingerprint)
            {
                LoadRecorded(good, sources.Library, call);
            }
            else
            {
                _building = Start(sources);
            }
        }

        return (_loaded, "");
    }

    // Waits for the build within what is left of the call's wait for builds.
    private static bool Finished(PluginBuild building, StrongBox<TimeSpan> call, TimeSpan budget)
    {
        var left = budget - call.Value;
        if (left <= TimeSpan.Zero)
            return building.Done.IsCompleted;
        var waiting = Stopwatch.StartNew();
        try
        {
            return building.Done.Wait(left);
        }
        finally
        {
            call.Value += waiting.Elapsed;
        }
    }

    private PluginBuild Start(PluginSources sources) => new(sources.Fingerprint, Task.Run(() => BuildAndRecord(sources)));

    // The build worker: a good build is loaded here, which proves it loads, and recorded at once. One that does not load is
    // removed, and the recorded good build stays.
    private (LoadedPlugin? Plugin, string? Failure) BuildAndRecord(PluginSources sources)
    {
        var result = PluginBuilds.Build(sources, _state);
        if (result.Built is not { } built)
            return (null, $"its C# library {sources.Library} failed to build: {result.Error}");
        try
        {
            var plugin = LoadedPlugin.Load(built, PluginBuilds.OutputOf(_state, built.Build), sources.Library);
            Record(built);
            return (plugin, null);
        }
        catch (HookFailedException ex)
        {
            PluginBuilds.Remove(_state, built.Build);
            return (null, ex.Message);
        }
    }

    // A good build recorded earlier, by this daemon or one before it.
    private void LoadRecorded(GoodBuild good, string library, StrongBox<TimeSpan> call)
    {
        try
        {
            Take(LoadedPlugin.Load(good, PluginBuilds.OutputOf(_state, good.Build), library));
        }
        catch (HookFailedException ex)
        {
            Fail(good.Fingerprint, ex.Message, call);
        }
    }

    private void Take(LoadedPlugin plugin)
    {
        Replace(plugin);
        _failed = null;
        if (GoodBuild.Read(_state)?.Build == plugin.Build)
            PluginBuilds.RemoveAllBut(_state, plugin.Build);
    }

    // A build not recorded leaves the one before recorded, and its output kept, for a guard without its daemon.
    private void Record(GoodBuild build)
    {
        try
        {
            build.Write(_state);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The build is still used; the record before it stays.
        }
    }

    private void Fail(string fingerprint, string reason, StrongBox<TimeSpan> call) =>
        _failed = new Failure(fingerprint, reason, _failed?.Fingerprint == fingerprint ? _failed.Count + 1 : 1, Stopwatch.GetTimestamp(), call);

    // Whatever the sources are now: only the recorded build is read.
    private (LoadedPlugin? Plugin, string Waiting) LastGood()
    {
        var library = PluginSources.ShownLibrary(_folder, _projectRoot);
        if (GoodBuild.Read(_state) is not { } good)
            return (null, $"has no build of its C# library {library} yet, so the guard skipped it; the guard daemon builds it");
        if (_loaded?.Build != good.Build)
            Replace(LoadedPlugin.Load(good, PluginBuilds.OutputOf(_state, good.Build), library));
        return (_loaded, "");
    }

    private void Replace(LoadedPlugin loaded)
    {
        var previous = _loaded;
        _loaded = loaded;
        previous?.Unload();
    }

    // The latest failure of a build of these inputs, the Count-th in a row, seen first by the call Call. Another call
    // builds them again: the next at once, then after a backoff that doubles from FirstBackoff up to LongestBackoff.
    private sealed record Failure(string Fingerprint, string Reason, int Count, long At, StrongBox<TimeSpan> Call)
    {
        private static readonly TimeSpan FirstBackoff = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan LongestBackoff = TimeSpan.FromMinutes(5);

        public bool DueAgain(StrongBox<TimeSpan> call) => !ReferenceEquals(call, Call) && Stopwatch.GetElapsedTime(At) >= Backoff;

        private TimeSpan Backoff => Count <= 1
            ? TimeSpan.Zero
            : TimeSpan.FromTicks(Math.Min(LongestBackoff.Ticks, FirstBackoff.Ticks << Math.Min(Count - 2, 8)));
    }
}
