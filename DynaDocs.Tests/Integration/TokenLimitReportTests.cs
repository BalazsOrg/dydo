namespace DynaDocs.Tests.Integration;

using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services;

[Collection("Integration")]
[Trait("Job", "trap: DYD-3314 a failed file listing looks like a clean tree")]
public sealed class TokenLimitReportTests : IDisposable
{
    private readonly string _tree = Directory.CreateTempSubdirectory("dydo-token-report-").FullName;

    public TokenLimitReportTests() => PushedRepository.Git(_tree, "init");

    public void Dispose() => LinkSafeDelete.DeleteTree(_tree);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedListing_ReportsUnavailableWithTheGitDiagnostic_AndExitsZero(bool json)
    {
        var index = Path.Combine(_tree, "truncated-index");
        File.WriteAllText(index, "DIRC");
        var previous = Environment.GetEnvironmentVariable("GIT_INDEX_FILE");
        try
        {
            Environment.SetEnvironmentVariable("GIT_INDEX_FILE", index);
            var listing = GitRunner.Run(_tree, "ls-files");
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
        finally
        {
            Environment.SetEnvironmentVariable("GIT_INDEX_FILE", previous);
        }
    }

    [Fact]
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
        string[] args = json ? [_tree, "--json"] : [_tree];
        var (exit, stdout, stderr) = await ConsoleCapture.AllAsync(() => TokenLimitCommand.Create().Parse(args).InvokeAsync());
        Assert.True(exit == 0, $"Expected advisory exit 0, got {exit}: {stderr} {stdout}");
        return stdout;
    }
}
