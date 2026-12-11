namespace DynaDocs.Services.Hooks;

/// <summary>A nudge's severity (DR 075 §5), weakest first: when several hooks answer one call, the strongest wins.</summary>
public enum HookSeverity
{
    Notice,
    Warn,
    Block,
}
