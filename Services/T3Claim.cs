namespace DynaDocs.Services;

/// <summary>Why a path is T3's, or, when not <paramref name="Certain"/>, why that cannot be told.</summary>
internal sealed record T3Claim(bool Certain, string Reason);
