namespace DynaDocs.Services;

/// <summary>
/// One run of the token-limit rule. <see cref="Scope"/> is <c>changed</c> against <see cref="Base"/>,
/// or <c>tree</c>, the whole tree, which is advisory. <see cref="BaseError"/> says why a changed-file
/// run could not compare: it is never a pass.
/// </summary>
internal sealed record TokenLimitReport(string Scope, string? Base, TokenLimit Limit, List<OverLimitFile> OverLimit,
    string? BaseError, string? ListingError = null)
{
    /// <summary>Every reason a changed-file run fails, as one line each; an advisory run has none.</summary>
    public List<string> Problems()
    {
        if (Scope != "changed") return [];
        if (BaseError != null) return [BaseError];
        return [.. Limit.Problems, .. OverLimit.Select(file =>
            $"{file.Path} is {file.Tokens} tokens (bytes ÷ 4), over the {Limit.Tokens}-token limit; "
            + $"split it, or list a file nobody writes by hand in {Limit.IgnoreFile} with a reason (DR 069)")];
    }
}
