namespace DynaDocs.Services.Map.Contract;

/// <summary>What a ticket's card says about the work on it.</summary>
/// <param name="Now">The started sub-tickets and Reviews, as <c>dydo survey board</c> prints them after <c>now:</c>.</param>
/// <param name="Verdict">The newest completed Review's verdict and key, such as <c>PASS DYD-12</c>, or null without one.</param>
/// <param name="Quiet">It is in progress and quiet for two hours.</param>
internal sealed record MapWork(List<MapPart> Now, string? Verdict, bool Quiet);
