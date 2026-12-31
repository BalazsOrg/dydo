namespace DynaDocs.Tests.Integration.GuardRoutes;

internal sealed record PrReadyRun(int Code, string Stdout, string Stderr)
{
    public string Output => Stdout + Stderr;

    public string[] NotReady => Lines(Stderr).Where(line => line.StartsWith("not ready:", StringComparison.Ordinal)).ToArray();

    public string[] Ready => Lines(Output).Where(line => line.StartsWith("ready:", StringComparison.Ordinal)).ToArray();

    public string Describe => $"exit {Code}\nstdout:\n{Stdout}\nstderr:\n{Stderr}";

    public void AssertReady()
    {
        Assert.True(Code == 0, Describe);
        Assert.Single(Ready);
        Assert.DoesNotContain("not ready:", Output);
    }

    public void AssertNotReady(int problems)
    {
        Assert.True(Code == 1, Describe);
        Assert.True(NotReady.Length == problems, $"expected {problems} not-ready lines\n{Describe}");
        Assert.DoesNotContain("not ready:", Stdout);
        Assert.Empty(Ready);
    }

    private static IEnumerable<string> Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
