namespace DynaDocs.Services;

internal sealed record PrCall(string? Repo, string? Branch = null, string? BranchForm = null, string? Wrapper = null,
    string? Directory = null);
