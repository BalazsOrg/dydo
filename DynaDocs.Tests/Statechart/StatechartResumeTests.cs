namespace DynaDocs.Tests.Statechart;

using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// <c>dydo statechart resume --request ABSOLUTE_REQUEST_JSON</c> through the built CLI in a
/// <see cref="StatechartSandbox"/>. Expected values come from <c>dydo/reference/dydo-commands-utilities.md</c>
/// (<c>resume</c>) and DR 062 §3-§5: resume takes the absolute saved request and verifies its inputs and
/// identities; changed inputs need a fresh plan; failure is non-success and keeps the pending request;
/// a completed request returns its recorded verdict only while its output still matches; a receipt is
/// never approval. The sandbox's only network is the fake server, which refuses every HTTPS tunnel, so
/// an approved resume of the release's real lock fails at its first download.
/// </summary>
[Collection("EndToEnd")]
public sealed class StatechartResumeTests : IDisposable
{
    private readonly StatechartSandbox _sandbox;

    public StatechartResumeTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        Model(_sandbox);
    }

    public void Dispose() => _sandbox.Dispose();

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md resume + DR 062 §5 and Consequences a resume whose download fails exits non-success, keeps the pending request, installs no component, asks only for the locked URL and leaves another lock's folder alone")]
    public void AResumeWhoseDownloadFails_KeepsTheRequest_AndInstallsNothing()
    {
        var request = Request(_sandbox);
        var locked = new Uri(StatechartDownloads.Select(Assets, Rid)[0].Url);
        var older = Path.Combine(_sandbox.ManagedRoot("deps"), new string('0', 64), Rid, "node");
        Directory.CreateDirectory(older);
        File.WriteAllText(Path.Combine(older, "node"), "an earlier lock's install");
        var kept = _sandbox.Snapshot(Path.GetDirectoryName(Path.GetDirectoryName(older))!);

        var result = _sandbox.Run(["resume", "--request", request]);

        Assert.Equal(kept, _sandbox.Snapshot(Path.GetDirectoryName(Path.GetDirectoryName(older))!));

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.True(File.Exists(request));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(request)!, "completed.json")));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(request)!, "failure-*.json"));
        Assert.Equal([$"CONNECT {locked.Host}:{locked.Port}"], _sandbox.Server.Requests);
        Assert.Empty(Directory.Exists(Store(_sandbox)) ? Directory.GetDirectories(Store(_sandbox)) : []);
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(Store(_sandbox))!, ".install-*"));
        Assert.False(Directory.Exists(Path.Combine(_sandbox.Project, "spaced model-chart")));
    }

    [Theory]
    [InlineData("spec")]
    [InlineData("config")]
    [Trait("Job", "contract: dydo-commands-utilities.md resume changed inputs require a fresh plan: refused before any download, request kept")]
    public void ChangedInputs_RefuseTheResume_BeforeAnyDownload_AndKeepTheRequest(string input)
    {
        var request = Request(_sandbox);
        File.AppendAllText(Path.Combine(_sandbox.Project, input == "spec" ? Spec : "spaced model.cfg"), "\\* changed during approval\n");

        var result = _sandbox.Run(["resume", "--request", request]);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Contains("fresh", result.Stderr);
        Assert.True(File.Exists(request));
        Assert.Empty(_sandbox.Server.Requests);
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §4 resume verifies the saved request's identity: a request edited after planning is refused before any download, and kept")]
    public void AnEditedSavedRequest_IsRefused_BeforeAnyDownload()
    {
        var request = Request(_sandbox);
        // Same request, other bytes: only the saved identity can tell.
        File.AppendAllText(request, " ");

        var result = _sandbox.Run(["resume", "--request", request]);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.True(File.Exists(request));
        Assert.Empty(_sandbox.Server.Requests);
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
    }

    [Theory]
    [InlineData("relative")]
    [InlineData("outside the request store")]
    [Trait("Job", "contract: dydo-commands-utilities.md resume takes the absolute saved request: any other path is an error that downloads nothing")]
    public void ARequestPathThatIsNotTheSavedAbsoluteOne_IsAnError(string path)
    {
        var request = Request(_sandbox);
        // A whole saved request folder, identity included, copied outside the store.
        var folder = Path.GetDirectoryName(request)!;
        var copy = Directory.CreateDirectory(Path.Combine(_sandbox.Project, Path.GetFileName(folder))).FullName;
        foreach (var file in Directory.GetFiles(folder)) File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        var argument = path == "relative" ? Path.GetRelativePath(_sandbox.Project, request) : Path.Combine(copy, "request.json");

        var result = _sandbox.Run(["resume", "--request", argument]);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.True(File.Exists(request));
        Assert.Empty(_sandbox.Server.Requests);
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [Trait("Job", "contract: dydo-commands-utilities.md resume a completed request returns its recorded verdict while its output still matches, preparing nothing")]
    public void ACompletedRequest_ReturnsItsRecordedVerdict_WithoutPreparingAgain(int verdict)
    {
        var request = Complete(verdict);
        var before = _sandbox.Snapshot(_sandbox.Project);

        var result = _sandbox.Run(["resume", "--request", request]);

        Assert.True(result.ExitCode == verdict, Describe(result));
        Assert.Equal(before, _sandbox.Snapshot(_sandbox.Project));
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
        Assert.Empty(_sandbox.Server.Requests);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md resume + DR 062 §3 a completion receipt whose output changed is no success: non-success, request kept")]
    public void ACompletedRequestWhoseOutputChanged_IsNoSuccess()
    {
        var request = Complete(0);
        File.AppendAllText(Path.Combine(_sandbox.Project, "spaced model-chart", "report.md"), "\nedited later");

        var result = _sandbox.Run(["resume", "--request", request]);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.True(File.Exists(request));
        Assert.Empty(_sandbox.Server.Requests);
    }

    // The receipt is written by dydo's own request store, as a completed checker run leaves it.
    private string Complete(int verdict)
    {
        var request = Request(_sandbox);
        var output = Directory.CreateDirectory(Path.Combine(_sandbox.Project, "spaced model-chart")).FullName;
        File.WriteAllText(Path.Combine(output, "report.md"), verdict == 0 ? "No error" : "Bound breaks");
        var store = Requests(_sandbox);
        store.Complete(request, store.Load(request, validateInputs: false), verdict);
        return request;
    }
}
