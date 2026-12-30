namespace DynaDocs.Models;

public class ValidationIssue
{
    public required string Severity { get; init; }
    public required string File { get; init; }
    public required string Message { get; init; }
}
