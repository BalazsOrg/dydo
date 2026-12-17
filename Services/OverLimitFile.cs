namespace DynaDocs.Services;

/// <summary>A file over the token limit, by its path from the repository root.</summary>
internal readonly record struct OverLimitFile(string Path, long Tokens);
