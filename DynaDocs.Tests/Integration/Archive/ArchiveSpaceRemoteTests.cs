namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveSpaceRemoteTests : LiveGitHubCaseBase
{
    private const long Roomy = 1L << 40;

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("configuration.md archive reserve (a shortfall before the fetch, or only once the fetch has landed, refuses with every target and the remote kept)")]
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
