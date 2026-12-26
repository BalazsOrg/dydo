namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;

/// <summary>
/// The reserve around the fetch (dydo/reference/configuration.md, archive: space is checked before the
/// fetch and immediately after it). The remote is ahead of the checkout, so the presence of its
/// commit distinguishes the two shortfalls even if the command polls the volume more than once.
/// </summary>
[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveSpaceRemoteTests : LiveGitHubCaseBase
{
    private const long Roomy = 1L << 40;

    [SkippableTheory]
    [Trait("Job", "contract: configuration.md archive reserve (a shortfall before the fetch, or only once the fetch has landed, refuses with every target and the remote kept)")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AShortfallAtOneCheck_KeepsEveryTarget(bool fetched)
    {
        var (tip, _) = LiveTopic();
        var ahead = RemoteOnlyCommit(tip, "pushed from elsewhere");
        PushElsewhere(ahead);
        var fetching = false;

        var result = await ArchiveWithAsync(new SafeDeleteDependencies
        {
            Checkpoint = step => fetching |= step == "before-fetch",
            Space = _ => fetching && Holds(ahead) == fetched ? (0, Roomy) : (Roomy, Roomy),
        }, Target(null));

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.True(fetching, "the run stopped before the fetch preflight");
        Assert.Contains("availableBytes=0;", result.Stdout);
        Assert.Equal(fetched, Holds(ahead));
        Assert.Equal(ahead, RemoteTopic());
        AssertLocalKept(tip, null);
        Assert.Empty(ArchiveIds());
        Assert.DoesNotContain("refs/dydo-fetch/", Git("for-each-ref", "--format=%(refname)"));
    }
}
