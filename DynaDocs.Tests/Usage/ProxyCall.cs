namespace DynaDocs.Tests.Usage;

internal sealed record ProxyCall(string Method, string Target, string? Authorization, string Body);
