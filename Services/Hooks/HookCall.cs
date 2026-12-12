namespace DynaDocs.Services.Hooks;

using System.Collections;
using System.Runtime.CompilerServices;

/// <summary>
/// A guard call's own environment and working directory, taken before the first hook that runs inside the guard's
/// process, a project's C# plugin, can change them (DR 075 §7). Each such hook starts from them and is put back to them,
/// a process hook started after one is given the call's environment and finds its program from the call's PATH and
/// directory alone (<see cref="Resolve"/>), and the dispatch puts them back before it decides. Once a plugin runs past its budget, its work may still run beside
/// whatever runs next in the process, so no other plugin of the call runs (<see cref="PluginsStoppedBy"/>). So no
/// plugin's change, not even one made after its budget ran out, reaches another hook's input or the answer. A call in
/// which no plugin runs never takes one, and its hooks meet the process as it is.
/// </summary>
public sealed class HookCall
{
    // A call is its payload, which every hook of the call reads.
    private static readonly ConditionalWeakTable<HookPayload, HookCall> Calls = new();

    private static readonly StringComparer NameComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly Dictionary<string, string> _environment = Snapshot();

    public string Directory { get; } = System.Environment.CurrentDirectory;

    public IReadOnlyDictionary<string, string> Environment => _environment;

    /// <summary>The plugin of this call that ran past its budget, the first one; null while none has.</summary>
    public string? PluginsStoppedBy { get; private set; }

    /// <summary>Records that <paramref name="hook"/> ran past its budget: no plugin runs in this call after it.</summary>
    public void StopPlugins(string hook) => PluginsStoppedBy ??= hook;

    /// <summary>
    /// <paramref name="program"/> as the call alone finds it, whatever a plugin left in the process: a path from the
    /// call's directory, and a bare name on the call's PATH, its relative folders read from the call's directory too.
    /// Throws <see cref="HookFailedException"/> when no folder of the call's PATH holds a bare name.
    /// </summary>
    public string Resolve(string program)
    {
        if (program.Length == 0 || Path.IsPathRooted(program))
            return program;
        if (program.Contains(Path.DirectorySeparatorChar) || program.Contains(Path.AltDirectorySeparatorChar))
            return Path.GetFullPath(program, Directory);
        string[] names = OperatingSystem.IsWindows() && !Path.HasExtension(program) ? [program, program + ".exe"] : [program];
        var path = _environment.GetValueOrDefault("PATH", "");
        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(folder => names.Select(name => Path.Combine(Path.GetFullPath(folder, Directory), name)))
            .FirstOrDefault(Runnable)
            ?? throw new HookFailedException($"it could not start: no folder of the call's PATH holds {program}");
    }

    private static bool Runnable(string file) =>
        File.Exists(file)
        && (OperatingSystem.IsWindows()
            || (File.GetUnixFileMode(file) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0);

    /// <summary>The state of the call <paramref name="payload"/> belongs to, taken now if no hook has taken it yet.</summary>
    public static HookCall Of(HookPayload payload) => Calls.GetValue(payload, _ => new HookCall());

    /// <summary>The state of the call <paramref name="payload"/> belongs to; null when no hook took it.</summary>
    public static HookCall? Taken(HookPayload payload) => Calls.TryGetValue(payload, out var call) ? call : null;

    /// <summary>Puts the process's environment and working directory back to the call's.</summary>
    public void Restore()
    {
        var now = Snapshot();
        foreach (var name in now.Keys.Where(name => !_environment.ContainsKey(name)))
            System.Environment.SetEnvironmentVariable(name, null);
        foreach (var (name, value) in _environment)
        {
            if (!now.TryGetValue(name, out var current) || current != value)
                System.Environment.SetEnvironmentVariable(name, value);
        }

        if (System.Environment.CurrentDirectory != Directory)
            System.Environment.CurrentDirectory = Directory;
    }

    private static Dictionary<string, string> Snapshot()
    {
        var environment = new Dictionary<string, string>(NameComparer);
        foreach (DictionaryEntry entry in System.Environment.GetEnvironmentVariables())
            environment[(string)entry.Key] = (string?)entry.Value ?? "";
        return environment;
    }
}
