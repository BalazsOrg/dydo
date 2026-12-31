namespace DynaDocs.Services;

internal sealed record TokenLimitReport(string Scope, string? Base, TokenLimit Limit, List<OverLimitFile> OverLimit,
    string? BaseError, string? ListingError = null)
{
    public List<string> Problems()
    {
        if (Scope != "changed") return [];
        if (BaseError != null) return [BaseError];
        return [.. Limit.Problems, .. OverLimit.Select(file =>
            $"{file.Path} is {file.Tokens} tokens (bytes ÷ 4), over the {Limit.Tokens}-token limit; "
            + $"split it, or list a file nobody writes by hand in {Limit.IgnoreFile} with a reason (DR 069)")];
    }
}
