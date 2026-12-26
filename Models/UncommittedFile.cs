namespace DynaDocs.Models;

internal sealed record UncommittedFile(string Path, string Kind, long Bytes, string? Sha256 = null);
