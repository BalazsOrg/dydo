namespace DynaDocs.Services.Hooks;

/// <summary>The host whose hook ran the guard. A hook may name one, and the guard skips it on any other call (DR 075 §6).</summary>
public enum HookHost
{
    Claude,
    Codex,
}
