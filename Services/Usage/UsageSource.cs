namespace DynaDocs.Services.Usage;

internal sealed record UsageSource(int Port, string KeyFile, TimeSpan Timeout)
{
    public static UsageSource Default => new(
        8317,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "cliproxyapi", "management.key"),
        TimeSpan.FromSeconds(15));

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
