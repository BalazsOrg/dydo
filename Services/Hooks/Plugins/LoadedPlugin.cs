namespace DynaDocs.Services.Hooks.Plugins;

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Loader;

/// <summary>
/// A good build of a C# library, loaded into a collectible <see cref="AssemblyLoadContext"/> of its own from the build's
/// output folder, which no later build writes. The dependencies the build copied beside the library load into the same
/// context; the framework's come from dydo's own. Each hook class is found, and made, once per load.
/// </summary>
[RequiresUnreferencedCode(PluginHook.LoadsCode)]
[RequiresDynamicCode(PluginHook.LoadsCode)]
internal sealed class LoadedPlugin
{
    private readonly AssemblyLoadContext _context;
    private readonly Assembly _assembly;
    private readonly string _library;
    private readonly ConcurrentDictionary<string, Func<string, string?>> _entries = new(StringComparer.Ordinal);

    private LoadedPlugin(AssemblyLoadContext context, Assembly assembly, string library, GoodBuild build)
    {
        _context = context;
        _assembly = assembly;
        _library = library;
        Fingerprint = build.Fingerprint;
        Build = build.Build;
    }

    /// <summary>The fingerprint of the sources this build was made from.</summary>
    public string Fingerprint { get; }

    public string Build { get; }

    /// <param name="output">The build's output folder.</param>
    /// <param name="library">The library's project file, as the agent is shown it.</param>
    public static LoadedPlugin Load(GoodBuild build, string output, string library)
    {
        var context = new AssemblyLoadContext($"dydo hooks {library} {build.Build}", isCollectible: true);
        context.Resolving += (loading, name) =>
            Path.Combine(output, name.Name + ".dll") is var dependency && File.Exists(dependency) ? loading.LoadFromAssemblyPath(dependency) : null;
        try
        {
            return new LoadedPlugin(context, context.LoadFromAssemblyPath(Path.Combine(output, build.Assembly)), library, build);
        }
        catch (Exception ex) when (ex is IOException or BadImageFormatException or ArgumentException)
        {
            context.Unload();
            throw new HookFailedException($"the build of its C# library {library} could not be loaded: {ex.Message}");
        }
    }

    /// <summary>
    /// The answer of the hook class <paramref name="entry"/> to <paramref name="payload"/>. Throws
    /// <see cref="HookFailedException"/> when the class is missing or cannot be made, when it throws, and when its answer
    /// is no <c>{"severity", "message"}</c> JSON.
    /// </summary>
    public HookAnswer? Answer(string entry, string payload)
    {
        if (!_entries.TryGetValue(entry, out var answer))
            _entries[entry] = answer = Resolve(entry);

        string? text;
        try
        {
            text = answer(payload);
        }
        catch (Exception ex)
        {
            throw new HookFailedException($"it threw {ex.GetType().Name}: {ex.Message}");
        }

        return HookAnswer.Parse(text ?? "");
    }

    /// <summary>Starts unloading the build: the context goes once nothing runs or holds its code.</summary>
    public void Unload()
    {
        _entries.Clear();
        _context.Unload();
    }

    private Func<string, string?> Resolve(string entry)
    {
        Type? type;
        try
        {
            type = _assembly.GetType(entry);
        }
        catch (Exception ex) when (ex is IOException or TypeLoadException or BadImageFormatException or ArgumentException)
        {
            throw new HookFailedException($"{entry} in its C# library {_library} could not be loaded: {ex.Message}");
        }

        if (type is not { IsClass: true, IsVisible: true })
            throw new HookFailedException($"its C# library {_library} has no public class {entry}");
        var method = type.GetMethod("Answer", BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static, [typeof(string)]);
        if (method == null || method.ReturnType != typeof(string))
            throw new HookFailedException($"{entry} has no public method string? Answer(string payload)");
        return method.IsStatic
            ? method.CreateDelegate<Func<string, string?>>()
            : method.CreateDelegate<Func<string, string?>>(Make(type, entry));
    }

    private static object Make(Type type, string entry)
    {
        try
        {
            return Activator.CreateInstance(type)!;
        }
        catch (Exception ex)
        {
            var cause = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
            throw new HookFailedException($"{entry} could not be made: {cause.GetType().Name}: {cause.Message}");
        }
    }
}
