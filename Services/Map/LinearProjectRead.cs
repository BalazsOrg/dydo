namespace DynaDocs.Services.Map;

using DynaDocs.Services.Map.Contract;

/// <summary>
/// One Project read for <c>dydo survey</c>: the map's graph and each graph issue's Linear priority by
/// issue id (0 is no priority). It never reaches the viewer.
/// </summary>
internal sealed record LinearProjectRead(MapGraph Graph, IReadOnlyDictionary<string, double> Priorities);
