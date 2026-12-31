namespace DynaDocs.Services.Usage;

using System.Text.Json;

internal static class UsageReader
{
    public static async Task<List<AccountUsage>> ReadAsync(UsageSource source, DateTimeOffset now, CancellationToken ct)
    {
        using var proxy = new UsageProxyClient(source);
        using var list = await proxy.ListAccountsAsync(ct);
        if (list.RootElement.Field("files") is not { ValueKind: JsonValueKind.Array } files)
            throw new UsageUnavailableException("CLIProxyAPI sent an unreadable account list");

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
        var limitReached = false;
        string? problem = null;
        try
        {
            using var usage = await ReadUsageAsync(proxy, provider, entry, ct);
            windows = UsageWindow.Read(provider, usage.RootElement, now);
            limitReached = UsageWindow.LimitReached(usage.RootElement);
            if (limitReached && !windows.Any(window => window.LeftPercent <= 0))
                problem = "the provider says its limit is reached";
        }
        catch (UsageUnavailableException ex)
        {
            problem = ex.Message;
        }

        var until = entry.Field("next_retry_after").AsTime();
        var cooldown = entry.Field("unavailable") is { ValueKind: JsonValueKind.True } ? new Cooldown(until, Passed: until <= now) : null;
        return new AccountUsage(provider, number, windows, problem, limitReached, cooldown);
    }

    private static async Task<JsonDocument> ReadUsageAsync(
        UsageProxyClient proxy, string provider, JsonElement entry, CancellationToken ct)
    {
        if (!UsageProxyClient.Reads(provider))
            throw new UsageUnavailableException("dydo reads no usage for this provider");
        if (entry.Field("auth_index").AsText() is not { Length: > 0 } authIndex)
            throw new UsageUnavailableException("the proxy lists it without an auth_index");

        return await proxy.ReadUsageAsync(provider, authIndex, ct);
    }

    private static string ProviderOf(JsonElement entry) =>
        entry.Field("provider").AsText()?.ToLowerInvariant() is { } provider && UsageProxyClient.Reads(provider) ? provider : "other";
}
