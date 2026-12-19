namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;

/// <summary>
/// The reserve around the fetch (dydo/reference/configuration.md, archive: space is checked before the
/// fetch and immediately after it; the dry run never fetches, and missing remote objects make its
/// estimate a lower bound). The remote is ahead of the checkout, so the fetch really brings objects;
/// the volume is the command's <see cref="SafeDeleteDependencies.Space"/> seam, short at exactly one check.
/// </summary>
[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveSpaceRemoteTests : LiveGitHubCaseBase
{
    private const long Roomy = 1L << 40;

    [Theory]
    [Trait("Job", "contract: configuration.md archive reserve (a shortfall before the fetch, or only once the fetch has landed, refuses with every target and the remote kept)")]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public async Task AShortfallAtOneCheck_KeepsEveryTarget(int shortAt, bool fetched)
    {
        var (tip, _) = LiveTopic();
        var ahead = RemoteOnlyCommit(tip, "pushed from elsewhere");
        PushElsewhere(ahead);
        var calls = 0;

        var result = await ArchiveWithAsync(new SafeDeleteDependencies
        {
            Space = _ => ++calls == shortAt ? (0, Roomy) : (Roomy, Roomy),
        }, Target(null));

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(shortAt, calls);
        Assert.Contains("availableBytes=0;", result.Stdout);
        Assert.Equal(fetched, Holds(ahead));
        Assert.Equal(ahead, RemoteTopic());
        AssertLocalKept(tip, null);
        Assert.Empty(ArchiveIds());
        Assert.DoesNotContain("refs/dydo-fetch/", Git("for-each-ref", "--format=%(refname)"));
    }

    [Fact]
    [Trait("Job", "contract: configuration.md archive and dydo archive --dry-run (remote objects the checkout lacks make the estimate a lower bound; nothing is fetched)")]
    public async Task DryRun_WithTheRemoteAhead_SaysItsEstimateIsALowerBound_AndFetchesNothing()
    {
        var (tip, _) = LiveTopic();
        var ahead = RemoteOnlyCommit(tip, "pushed from elsewhere");
        PushElsewhere(ahead);
        var calls = 0;

        var result = await ArchiveWithAsync(new SafeDeleteDependencies
        {
            Space = _ => { calls++; return (Roomy, Roomy); },
        }, [.. Target(null), "--dry-run"]);

        result.AssertSuccess();
        Assert.Contains("remote objects=unknown; lower-bound estimate (no fetch)", result.Stdout);
        Assert.Equal(1, calls);
        Assert.False(Holds(ahead), "the dry run fetched the remote's commit");
        Assert.Equal(ahead, RemoteTopic());
        AssertLocalKept(tip, null);
    }
}
