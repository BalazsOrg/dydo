namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveLiveFakeTests : LiveGitHubCaseBase
{
    private static readonly string[] OwnListing =
    [
        "api", "graphql", "-f", "query=query { repository { pullRequests { totalCount } } }",
        "-f", "owner=owner", "-f", "name=repo", "-f", "qualifiedName=refs/heads/topic", "-F", "endCursor=null",
    ];

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("hermetic (a live listing describes the served ref: its commit while it exists, its absence once it is deleted, a recreated ref again)")]
    [Trait("Job", "contract: DYD-3322 hermetic (a live listing describes the served ref: its commit while it exists, its absence once it is deleted, a recreated ref again)")]
    public void LiveListing_FollowsTheServedRef()
    {
        var (tip, _) = LiveTopic();
        var main = Git("rev-parse", "main");

        var present = ListedRef();
        GitIn(Bare, "update-ref", "-d", "refs/heads/topic");
        var deleted = ListedRef();
        PushElsewhere(main);
        var recreated = ListedRef();

        Assert.Equal(tip, (string?)present!["target"]!["oid"]);
        Assert.Null(deleted);
        Assert.Equal(main, (string?)recreated!["target"]!["oid"]);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("hermetic (a live listing needs a served repository: without one the fake gh refuses, as GitHub has no such repository)")]
    [Trait("Job", "contract: DYD-3322 hermetic (a live listing needs a served repository: without one the fake gh refuses, as GitHub has no such repository)")]
    public void LiveListing_WithoutAServedRepository_IsRefused()
    {
        LiveTopic();
        GitHub.Target("owner/gone", "topic");

        var (exit, _) = Gh([.. OwnListing.Select(arg => arg == "name=repo" ? "name=gone" : arg)]);

        Assert.Equal(98, exit);
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("hermetic (an answer scripted from GitHub's nth read on is served from that read on, and the reads before it are unchanged)")]
    [Trait("Job", "contract: DYD-3322 hermetic (an answer scripted from GitHub's nth read on is served from that read on, and the reads before it are unchanged)")]
    public void AnswerFrom_ChangesGitHubFromTheNthReadOn()
    {
        Metadata();
        GitHub.AnswerFrom("metadata", "first", 2, new JsonObject { ["node_id"] = "R_later" });

        var reads = Enumerable.Range(0, 3).Select(_ => (string?)JsonNode.Parse(Gh("api", "--hostname", "github.com", "repos/owner/repo").Out)!["node_id"]).ToList();

        Assert.Equal([RepoId, "R_later", "R_later"], reads);
        Assert.Equal(3, GitHub.Served("metadata", "first"));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("hermetic (a rival push lands once, before the next push reaches the served repository, so a lease on the old commit sees it)")]
    [Trait("Job", "contract: DYD-3322 hermetic (a rival push lands once, before the next push reaches the served repository, so a lease on the old commit sees it)")]
    public void RivalPush_LandsOnceBeforeTheNextPush()
    {
        var (tip, _) = LiveTopic();
        var main = Git("rev-parse", "main");
        File.WriteAllText(Host.RivalPush, $"refs/heads/topic {main}\n");

        var leased = DynaDocs.Services.GitRunner.Run(TestDir, "push", "-q", $"--force-with-lease=refs/heads/topic:{tip}", "origin", ":refs/heads/topic");
        var afterLease = RemoteTopic();
        PushElsewhere(tip);
        Git("push", "-q", "origin", "main:refs/heads/second");

        Assert.False(leased.Ok, "the lease on the old commit pushed over the rival");
        Assert.Equal(main, afterLease);
        Assert.Equal(tip, RemoteTopic());
    }

    private JsonNode? ListedRef()
    {
        var (exit, output) = Gh(OwnListing);
        Assert.Equal(0, exit);
        return JsonNode.Parse(output)!["data"]!["repository"]!["ref"];
    }

    private static (int Exit, string Out) Gh(params string[] args)
    {
        var start = new ProcessStartInfo("gh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }
}
