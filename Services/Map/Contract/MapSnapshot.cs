namespace DynaDocs.Services.Map.Contract;

internal sealed record MapSnapshot(MapGraph Graph, DateTimeOffset FetchedAt);
