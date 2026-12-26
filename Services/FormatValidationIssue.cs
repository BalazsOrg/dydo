namespace DynaDocs.Services;

public record FormatValidationIssue(
    string Message,
    bool IsError
);
