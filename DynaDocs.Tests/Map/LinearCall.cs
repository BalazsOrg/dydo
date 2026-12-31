namespace DynaDocs.Tests.Map;

internal sealed record LinearCall(
    string Operation,
    string Query,
    Dictionary<string, string?> Variables,
    string? Authorization,
    string Method,
    string? ContentType)
{
    public string? Var(string name) => Variables.GetValueOrDefault(name);
}
