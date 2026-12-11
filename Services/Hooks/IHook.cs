namespace DynaDocs.Services.Hooks;

/// <summary>
/// Code the guard runs on a host event (DR 075 §5): compiled into dydo, a project's C# plugin, or a
/// program in any other language. The dispatcher meets every kind through this one interface.
/// </summary>
public interface IHook
{
    /// <summary>Unique among a call's hooks; the warn register keys on it. A project hook's is <c>&lt;folder&gt;/&lt;name&gt;</c>.</summary>
    string Name { get; }

    HookDeclaration Declaration { get; }

    /// <summary>The hook's answer to a call it handles, or null when it does not bite. A hook that throws is broken.</summary>
    HookAnswer? Answer(HookPayload payload);
}
