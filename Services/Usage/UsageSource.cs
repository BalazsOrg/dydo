namespace DynaDocs.Services.Usage;

/// <summary>
/// Where <c>dydo usage</c> reads: the port on this machine CLIProxyAPI listens on, the file holding its
/// management key, and how long one answer may take. The command line offers no way to change them,
/// because the key can also change the proxy's settings and accounts; only tests pass their own.
/// </summary>
internal sealed record UsageSource(int Port, string KeyFile, TimeSpan Timeout)
{
    public static UsageSource Default => new(
        8317,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "cliproxyapi", "management.key"),
        TimeSpan.FromSeconds(15));

    /// <summary>The management key. No error here or later may carry what the file holds.</summary>
    public string ReadKey()
    {
        string key;
        try
        {
            key = File.ReadAllText(KeyFile).Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UsageUnavailableException($"cannot read CLIProxyAPI's management key file {KeyFile}");
        }

        return key.Length > 0 && key.All(character => character is > ' ' and <= '~')
            ? key
            : throw new UsageUnavailableException($"CLIProxyAPI's management key file {KeyFile} holds no usable key");
    }
}
