namespace DynaDocs.Services.Hooks;

/// <summary>
/// A call's hooks, merged. <see cref="Refusal"/> is null when they let the call through,
/// <see cref="HookSeverity.Warn"/> when warns refuse it until its identical retry, and
/// <see cref="HookSeverity.Block"/> when a block refuses it. <see cref="Lines"/> is what the agent is
/// shown, strongest first, each led by its severity.
/// </summary>
public sealed record HookVerdict(HookSeverity? Refusal, IReadOnlyList<string> Lines)
{
    public static HookVerdict Silent { get; } = new(null, []);

    /// <summary>A notice from the dispatch itself, which lets the call through.</summary>
    public static HookVerdict Notice(string message) => new(null, [HookDispatcher.Line(HookSeverity.Notice, message)]);
}
