namespace DynaDocs.Services.Hooks.Plugins;

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

/// <summary>
/// A project's C# hook (DR 075 §8): a class in the C# class library of its folder in <c>hooks/</c>, which the guard
/// daemon builds when its sources are newer and loads as a plugin (<see cref="PluginLibrary"/>). The class needs no
/// package from dydo. It has a public method <c>string? Answer(string payload)</c>, static, or on one instance its public
/// parameterless constructor makes: the method reads the call's normalized JSON (<see cref="HookPayload.Json"/>) and
/// returns <c>{"severity", "message"}</c> JSON (<see cref="HookAnswer.Parse"/>), or null or empty when it does not bite.
/// It runs in the guard's process under its budget, in the call's directory and environment, as a process hook would,
/// with the console taken from it, so nothing it prints reaches the host.
/// <para>
/// While its library builds, where it has no build to load, and where this dydo cannot load code, the hook is skipped
/// with a notice. A failed build, a build that does not load, a missing entry, a throw or a run past its budget make it
/// broken (DR 075 §7).
/// </para>
/// </summary>
public sealed class PluginHook(string name, string folder, string entry, HookDeclaration declaration) : IHook
{
    internal const string LoadsCode = "A C# hook plugin is code built and loaded at run time, which only the JIT guard daemon runs.";

    private const string OnlyWithDynamicCode =
        "Reached only where code can be loaded: the JIT dydo, which is never trimmed. The AOT dydo, where " +
        "RuntimeFeature.IsDynamicCodeSupported is false, compiles this call away.";

    public string Name => name;

    public HookDeclaration Declaration => declaration;

    public HookAnswer? Answer(HookPayload payload) =>
        RuntimeFeature.IsDynamicCodeSupported
            ? AnswerLoaded(payload)
            : Skipped("is a C# plugin, which only the JIT guard daemon can load, so this dydo skipped it");

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = OnlyWithDynamicCode)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = OnlyWithDynamicCode)]
    private HookAnswer? AnswerLoaded(HookPayload payload)
    {
        var (plugin, waiting) = PluginLibrary.For(folder).Ready(payload, declaration.Budget);
        if (plugin == null)
            return Skipped(waiting);
        return InTheCallsPlace(payload.Cwd, () => BoundedHook.Run(declaration, () => plugin.Answer(entry, payload.Json)));
    }

    private HookAnswer Skipped(string why) => new(HookSeverity.Notice, $"hook {name} {why}");

    // The call's environment is the process's already. Everything is restored before the call goes on, so a hook past
    // its budget, which the daemon retires over, meets the guard's own console and directory afterwards.
    private static HookAnswer? InTheCallsPlace(string cwd, Func<HookAnswer?> run)
    {
        var (directory, stdout, stderr) = (Environment.CurrentDirectory, Console.Out, Console.Error);
        try
        {
            Environment.CurrentDirectory = cwd;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new HookFailedException($"it cannot run in the call's directory {cwd}: {ex.Message}");
        }

        Console.SetOut(TextWriter.Null);
        Console.SetError(TextWriter.Null);
        try
        {
            return run();
        }
        finally
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            Environment.CurrentDirectory = directory;
        }
    }
}
