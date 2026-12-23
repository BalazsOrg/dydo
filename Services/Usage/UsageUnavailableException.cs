namespace DynaDocs.Services.Usage;

/// <summary>
/// Usage could not be read. The message is printed as it is, so it is always dydo's own words: never
/// text from the proxy, a provider or another exception, which may name an account.
/// </summary>
internal sealed class UsageUnavailableException(string message) : Exception(message);
