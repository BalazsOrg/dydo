namespace DynaDocs.Services.Statechart;

internal static class StatechartOuterLifetime
{
    public static async Task ObserveAsync(Stream input, CancellationTokenSource owner)
    {
        try
        {
            await input.ReadExactlyAsync(new byte[1]);
        }
        catch (IOException) { }
        try { await owner.CancelAsync(); }
        catch (ObjectDisposedException) { }
    }
}
