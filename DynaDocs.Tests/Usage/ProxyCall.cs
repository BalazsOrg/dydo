namespace DynaDocs.Tests.Usage;

/// <summary>One request the fake proxy got, whole enough to prove what dydo sent.</summary>
internal sealed record ProxyCall(string Method, string Target, string? Authorization, string Body);
