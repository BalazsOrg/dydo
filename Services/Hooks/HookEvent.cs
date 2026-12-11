namespace DynaDocs.Services.Hooks;

/// <summary>The host events the guard dispatches hooks on (DR 075 §6).</summary>
public enum HookEvent
{
    PreToolUse,
    PostToolUse,
}
