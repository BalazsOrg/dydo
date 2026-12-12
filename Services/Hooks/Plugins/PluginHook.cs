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
/// with the console taken from it, so nothing it prints reaches the host, and what it changes is put back after it.
/// <para>
/// While its library builds, where it has no build to load, where this dydo cannot load code, and after another plugin of
/// the call ran past its budget, the hook is skipped with a notice. A failed build, a build that does not load, a missing
/// entry, a throw or a run past its budget make it broken (DR 075 §7).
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
        // Before any plugin code of the call runs, a reload's included.
        var call = HookCall.Of(payload);
        if (call.PluginsStoppedBy is { } stopper)
            return Skipped($"was skipped: C# plugin {stopper} ran past its budget in this call and may still be running, so no other plugin runs beside it");
        var (plugin, waiting) = PluginLibrary.For(folder).Ready(payload, declaration.Budget);
        if (plugin == null)
            return Skipped(waiting);
        return InTheCallsPlace(call, payload.Cwd, () => BoundedHook.Run(declaration,
            () => PluginConsole.AsPlugin(() => plugin.Answer(entry, payload.Json)), () => call.StopPlugins(name)));
    }

    private HookAnswer Skipped(string why) => new(HookSeverity.Notice, $"hook {name} {why}");

    // As a process hook runs: from the call's own environment (HookCall), in the payload's working directory, with a
    // console that takes nothing in and lets nothing out (PluginConsole). All of it is put back before the call goes on,
    // after a timeout too, and the console stays gated, so neither the plugin nor work it left running past its budget,
    // which the daemon retires over, reaches a later hook or the answer.
    private static HookAnswer? InTheCallsPlace(HookCall call, string cwd, Func<HookAnswer?> run)
    {
        var (stdout, stderr) = PluginConsole.Gate();
        var stdin = Console.In;
        call.Restore();
        try
        {
            Environment.CurrentDirectory = cwd;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new HookFailedException($"it cannot run in the call's directory {cwd}: {ex.Message}");
        }

        Console.SetIn(TextReader.Null);
        try
        {
            return run();
        }
        finally
        {
            Console.SetIn(stdin);
            Console.SetOut(stdout);
            Console.SetError(stderr);
            call.Restore();
        }
    }
}
