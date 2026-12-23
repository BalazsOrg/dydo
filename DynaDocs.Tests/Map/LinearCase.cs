namespace DynaDocs.Tests.Map;

/// <summary>
/// One case's fake Linear and the isolated environment pointing at it. Built in one step, so a setup that
/// fails, such as a refused fixture root, closes the fake's loopback listener before the exception
/// leaves, and dispose closes it even when restoring the environment throws (DYD-3370).
/// </summary>
internal sealed class LinearCase : IDisposable
{
    private LinearCase(FakeLinear linear, LinearIsolation env)
    {
        Linear = linear;
        Env = env;
    }

    public FakeLinear Linear { get; }

    public LinearIsolation Env { get; }

    /// <param name="parent">Where the scratch folder goes; the fixture root by default.</param>
    /// <param name="made">Sees the fake as soon as it exists, so a proof can check a failed setup closed it.</param>
    public static LinearCase Start(string? parent = null, Action<FakeLinear>? made = null)
    {
        var linear = new FakeLinear();
        made?.Invoke(linear);
        try
        {
            return new LinearCase(linear, new LinearIsolation(linear.Endpoint, parent));
        }
        catch
        {
            linear.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        try
        {
            Env.Dispose();
        }
        finally
        {
            Linear.Dispose();
        }
    }
}
