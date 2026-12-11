namespace DynaDocs.Services.GuardClient;

/// <summary>A call's answer, and why it fell back when the daemon did not give it.</summary>
public sealed record GuardClientResult(GuardAnswer Answer, GuardFallbackReason? FellBack);
