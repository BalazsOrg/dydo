namespace DynaDocs.Services.Hooks;

/// <summary>The hooks compiled into dydo. The guard runs them on every call, before a project's own. None ship yet.</summary>
public static class HookRegistry
{
    public static IReadOnlyList<IHook> Shipped { get; } = [];
}
