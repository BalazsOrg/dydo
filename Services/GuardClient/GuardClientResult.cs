namespace DynaDocs.Services.GuardClient;

/// <summary>A call's answer, and why the daemon did not give it; null when it did.</summary>
public sealed record GuardClientResult(GuardAnswer Answer, GuardFallbackReason? Unanswered);
