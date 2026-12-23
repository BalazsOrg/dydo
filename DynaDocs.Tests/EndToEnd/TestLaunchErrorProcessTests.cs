namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using Dytest.TestTags;

[Collection("EndToEnd")]
public sealed class TestLaunchErrorProcessTests(EndToEndFixture fixture)
{
    [SkippableFact]
    [Feature("dydo.test"), EndToEndTest, Trap("dydo test reported a dytest file still open for writing (ETXTBSY) as a missing DYTEST installation")]
    [Trait("Job", "trap: DYD-3254 dydo test reported ETXTBSY as a missing DYTEST installation")]
    public async Task Test_DytestOpenForWriting_ReportsTextFileBusyWithoutInstallHint()
    {
        if (!OperatingSystem.IsLinux())
            throw new SkipException("dydo test is Linux-only (DYD-3245).");

        var root = Directory.CreateTempSubdirectory("dydo-test-busy-");
        try
        {
            using var writer = new FileStream(Path.Combine(root.FullName, "dytest"), new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            });
            writer.Write("#!/bin/sh\nexit 0\n"u8);
            writer.Flush();

            var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
            {
                WorkingDirectory = root.FullName,
                ArgumentList = { fixture.DllPath, "test" },
                Environment = { ["PATH"] = root.FullName, ["LC_ALL"] = "C" },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            using var process = Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            var error = await stderr;
            Assert.True(process.ExitCode != 0, $"Expected a launch failure, got exit 0. stderr: {error}");
            Assert.Equal("", await stdout);
            Assert.Contains("Text file busy", error);
            Assert.DoesNotContain("DYTEST is not installed", error);
            Assert.DoesNotContain("pipx install", error);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
