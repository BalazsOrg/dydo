namespace DynaDocs.Services.Usage;

using System.Text.Json;

/// <summary>
/// Reads every enabled account's usage through CLIProxyAPI, ported from LC's prioritise.py (LC-1283,
/// LC-1421). One account that cannot be read says why and leaves the others standing.
/// </summary>
internal static class UsageReader
{
    /// <exception cref="UsageUnavailableException">No account could be listed.</exception>
    public static async Task<List<AccountUsage>> ReadAsync(UsageSource source, DateTimeOffset now, CancellationToken ct)
    {
        using var proxy = new UsageProxyClient(source);
        using var list = await proxy.ListAccountsAsync(ct);
        if (list.RootElement.Field("files") is not { ValueKind: JsonValueKind.Array } files)
            throw new UsageUnavailableException("CLIProxyAPI sent an unreadable account list");

        // The proxy lists accounts by file name, so an account keeps its number from run to run.
        var reads = files.EnumerateArray()
            .Where(entry => entry.Field("disabled") is not { ValueKind: JsonValueKind.True })
            .GroupBy(ProviderOf)
            .SelectMany(provider => provider.Select((entry, index) => ReadAccountAsync(proxy, provider.Key, index + 1, entry, now, ct)));
        return [.. AccountUsage.InOrder(await Task.WhenAll(reads))];
    }

    private static async Task<AccountUsage> ReadAccountAsync(
        UsageProxyClient proxy, string provider, int number, JsonElement entry, DateTimeOffset now, CancellationToken ct)
    {
        List<UsageWindow> windows = [];
        string? problem = null;
        try
        {
            windows = await ReadWindowsAsync(proxy, provider, entry, now, ct);
        }
        catch (UsageUnavailableException ex)
        {
            problem = ex.Message;
        }

        var cooling = entry.Field("unavailable") is { ValueKind: JsonValueKind.True };
        var until = entry.Field("next_retry_after").AsTime();
        return new AccountUsage(provider, number, windows, problem, cooling, until > now ? until : null);
    }

    private static async Task<List<UsageWindow>> ReadWindowsAsync(
        UsageProxyClient proxy, string provider, JsonElement entry, DateTimeOffset now, CancellationToken ct)
    {
        if (!UsageProxyClient.Reads(provider))
            throw new UsageUnavailableException("dydo reads no usage for this provider");
        if (entry.Field("auth_index").AsText() is not { Length: > 0 } authIndex)
            throw new UsageUnavailableException("the proxy lists it without an auth_index");

        using var usage = await proxy.ReadUsageAsync(provider, authIndex, ct);
        var windows = UsageWindow.Read(provider, usage.RootElement, now);
        return windows.Count > 0 ? windows : throw new UsageUnavailableException("the usage answer holds no quota window");
    }

    // A provider is a plain word; anything else could be a name someone gave an account, so it is not printed.
    private static string ProviderOf(JsonElement entry) =>
        entry.Field("provider").AsText() is { Length: > 0 } provider && provider.All(character => char.IsAsciiLetterOrDigit(character) || character == '-')
            ? provider.ToLowerInvariant()
            : "other";
}
