namespace DynaDocs.Tests.Integration.GuardRoutes;

/// <summary>A <c>dydo pr-ready</c> run's exit code and output, split into lines.</summary>
internal sealed record PrReadyRun(int Code, string Stdout, string Stderr)
{
    public string Output => Stdout + Stderr;

    /// <summary>The stderr lines that start <c>not ready:</c>.</summary>
    public string[] NotReady => Lines(Stderr).Where(line => line.StartsWith("not ready:", StringComparison.Ordinal)).ToArray();

    /// <summary>Every <c>ready:</c> line, on either stream.</summary>
    public string[] Ready => Lines(Output).Where(line => line.StartsWith("ready:", StringComparison.Ordinal)).ToArray();

    public string Describe => $"exit {Code}\nstdout:\n{Stdout}\nstderr:\n{Stderr}";

    /// <summary>One <c>ready:</c> line, no <c>not ready:</c> line on either stream, exit 0.</summary>
    public void AssertReady()
    {
        Assert.True(Code == 0, Describe);
        Assert.Single(Ready);
        Assert.DoesNotContain("not ready:", Output);
    }

    /// <summary>Exactly <paramref name="problems"/> <c>not ready:</c> lines on stderr, none on stdout, no <c>ready:</c> line, exit 1.</summary>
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
