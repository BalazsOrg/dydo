namespace DynaDocs.Tests.Integration.TokenLimits;

using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Tests.Machine;
using Dytest.TestTags;

[Collection("Integration")]
[Trait("Job", "trap: DYD-3314 a failed file listing looks like a clean tree")]
public sealed class TokenLimitReportTests : IDisposable
{
    private readonly MachineIsolation _machine = new("dydo-token-report-");

    public TokenLimitReportTests() => _machine.Setup(() => PushedRepository.Git(_machine.Scratch, "init", Tree));

    private string Tree => Path.Combine(_machine.Scratch, "tree");

    public void Dispose() => _machine.Dispose();

    [Theory]
    [Feature("dydo.token-limit"), IntegrationTest(typeof(TokenLimitCommand)), Trap("a failed file listing looks like a clean tree")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedListing_ReportsUnavailableWithTheGitDiagnostic_AndExitsZero(bool json)
    {
        var index = Path.Combine(_machine.Scratch, "truncated-index");
        File.WriteAllText(index, "DIRC");
        _machine.Set("GIT_INDEX_FILE", index);
        var listing = GitRunner.Run(Tree, "ls-files");
        Assert.False(listing.Ok);
        Assert.NotEmpty(listing.Error);

        var output = await Advisory(json);

        if (json)
        {
            using var result = JsonDocument.Parse(output);
            var report = result.RootElement;
            Assert.True(report.TryGetProperty("available", out var available), output);
            Assert.False(available.GetBoolean(), output);
            Assert.Contains(listing.Error, report.GetProperty("error").GetString());
        }
        else
        {
            Assert.Contains("unavailable", output);
            Assert.Contains(listing.Error, output);
            Assert.DoesNotContain("0 files over", output);
        }
    }

    [Fact]
    [Feature("dydo.token-limit"), IntegrationTest(typeof(TokenLimitCommand)), Trap("a failed file listing looks like a clean tree")]
    public async Task EmptyTree_ReportsZeroFilesWithoutAnError()
    {
        var text = await Advisory(false);
        Assert.Contains("0 files over", text);
        Assert.DoesNotContain("unavailable", text);

        var output = await Advisory(true);
        using var result = JsonDocument.Parse(output);
        var report = result.RootElement;
        Assert.True(report.TryGetProperty("available", out var available), output);
        Assert.True(available.GetBoolean(), output);
        Assert.Null(report.GetProperty("error").GetString());
        Assert.Empty(report.GetProperty("overLimit").EnumerateArray());
    }

    private async Task<string> Advisory(bool json)
    {
        string[] args = json ? [Tree, "--json"] : [Tree];
        var (exit, stdout, stderr) = await ConsoleCapture.AllAsync(() => TokenLimitCommand.Create().Parse(args).InvokeAsync());
        Assert.True(exit == 0, $"Expected advisory exit 0, got {exit}: {stderr} {stdout}");
        return stdout;
    }
}
