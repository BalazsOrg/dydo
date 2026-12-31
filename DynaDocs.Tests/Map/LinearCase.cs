namespace DynaDocs.Tests.Map;

internal sealed class LinearCase : IDisposable
{
    private LinearCase(FakeLinear linear, LinearIsolation env)
    {
        Linear = linear;
        Env = env;
    }

    public FakeLinear Linear { get; }

    public LinearIsolation Env { get; }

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
