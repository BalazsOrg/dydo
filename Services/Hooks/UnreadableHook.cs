namespace DynaDocs.Services.Hooks;

/// <summary>A declaration the guard cannot read: a broken hook, which speaks on every call until it is fixed.</summary>
public sealed class UnreadableHook(string name, string reason) : IHook
{
    public string Name => name;

    public HookDeclaration Declaration => HookDeclaration.Everything;

    public HookAnswer? Answer(HookPayload payload) => throw new HookFailedException(reason);
}
