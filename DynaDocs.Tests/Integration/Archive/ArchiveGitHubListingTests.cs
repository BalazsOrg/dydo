namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveGitHubListingTests : GitHubCaseBase
{
    public static TheoryData<string> BrokenPaging =>
    [
        "the count changes between pages", "a PR repeats on a later page", "a cursor repeats",
        "a page with PRs has no cursor", "the last page leaves PRs unread", "a next page is promised after an empty page",
        "a next page is promised after every PR was read", "a page holds more than the 100 PRs asked for",
    ];

    public static TheoryData<string> DifferentRef =>
    [
        "GitHub's ref is at another commit", "GitHub's ref belongs to another repository",
        "GitHub's ref has another name", "GitHub has no such ref",
    ];

    public static TheoryData<string> UnprovedAbsence =>
    [
        "GitHub shows the ref", "a public fork", "a public repository with forks",
        "an open PR's deleted head was topic", "an open PR is based on topic",
    ];

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (complete listings are required; incomplete responses refuse)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (complete listings are required; incomplete responses refuse)")]
    [MemberData(nameof(BrokenPaging))]
    public async Task BrokenPaging_KeepsTheTarget(string row)
    {
        var tip = PublishedTopic();
        JsonObject Work(int n) => Pull($"PR_{n}", $"work-{n}", "main");
        switch (row)
        {
            case "the count changes between pages":
                Own(tip, FakeGitHub.Page([Work(1)], 2, "c1", hasNext: true));
                Own(tip, FakeGitHub.Page([Work(2), Work(3)], 3, "c2", hasNext: false), "c1");
                break;
            case "a PR repeats on a later page":
                Own(tip, FakeGitHub.Page([Work(1)], 2, "c1", hasNext: true));
                Own(tip, FakeGitHub.Page([Work(1), Work(2)], 2, "c2", hasNext: false), "c1");
                break;
            case "a cursor repeats":
                Own(tip, FakeGitHub.Page([Work(1)], 2, "c1", hasNext: true));
                Own(tip, FakeGitHub.Page([Work(2)], 2, "c1", hasNext: false), "c1");
                break;
            case "a page with PRs has no cursor": Own(tip, FakeGitHub.Page([Work(1)], 2, null, hasNext: true)); break;
            case "the last page leaves PRs unread": Own(tip, FakeGitHub.Page([Work(1)], 2, "c1", hasNext: false)); break;
            case "a next page is promised after an empty page":
                Own(tip, FakeGitHub.Page([], 1, "c1", hasNext: true));
                Own(tip, FakeGitHub.Page([Work(1)], 1, "c2", hasNext: false), "c1");
                break;
            case "a next page is promised after every PR was read":
                Own(tip, FakeGitHub.Page([Work(1)], 1, "c1", hasNext: true));
                Own(tip, FakeGitHub.Page([], 1, null, hasNext: false), "c1");
                break;
            case "a page holds more than the 100 PRs asked for":
                Own(tip, Last([.. Enumerable.Range(1, 101).Select(Work)]));
                break;
        }

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (GitHub's answer must be about the exact same-name remote ref at its OID)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (GitHub's answer must be about the exact same-name remote ref at its OID)")]
    [MemberData(nameof(DifferentRef))]
    public async Task RefIdentity_ThatDiffersFromTheRemote_KeepsTheTarget(string row)
    {
        var tip = PublishedTopic();
        var main = Git("rev-parse", "main");
        foreach (var kind in new[] { "heads", "own" })
        {
            var listing = FakeGitHub.Listing(RepoId, Slug, "topic", row == "GitHub's ref is at another commit" ? main : tip, kind == "heads", Last([]));
            var reference = listing["data"]!["repository"]!.AsObject();
            switch (row)
            {
                case "GitHub's ref belongs to another repository":
                    reference["ref"]!["repository"] = new JsonObject { ["id"] = UpstreamId, ["nameWithOwner"] = UpstreamSlug };
                    break;
                case "GitHub's ref has another name": reference["ref"]!["name"] = "topic-2"; break;
                case "GitHub has no such ref": reference["ref"] = null; break;
            }
            GitHub.Answer(kind, "first", listing);
        }

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (an initially absent same-name ref needs a public or private closed-world repository and complete own listings proving no PR uses the name; other absence refuses)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (an initially absent same-name ref needs a public or private closed-world repository and complete own listings proving no PR uses the name; other absence refuses)")]
    [MemberData(nameof(UnprovedAbsence))]
    public async Task InitiallyAbsentRef_Unproved_KeepsTheTarget(string row)
    {
        var tip = LocalTopic();
        switch (row)
        {
            case "GitHub shows the ref": Eligible(tip); break;
            case "a public fork": Eligible(null, fork: true); break;
            case "a public repository with forks": Eligible(null, forks: 3); break;
            case "an open PR's deleted head was topic": Own(null, Last([Pull("PR_1", "topic", "main")])); break;
            case "an open PR is based on topic": Own(null, Last([Pull("PR_1", "work", "topic")])); break;
        }

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (an initially absent same-name ref proved unused: no push, archived and removed locally)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (an initially absent same-name ref proved unused: no push, archived and removed locally)")]
    [InlineData("public", false)]
    [InlineData("private", false)]
    [InlineData("public", true)]
    public async Task InitiallyAbsentRef_ProvedUnused_IsArchivedHere_WithoutAPush(string visibility, bool forkPullRequest)
    {
        var tip = LocalTopic();
        Eligible(null, visibility);
        if (forkPullRequest)
            Own(null, Last([Pull("PR_1", "topic", "main", headRepo: new(ForkId, ForkSlug))]));
        var remote = RemoteRefs();
        File.Delete(Host.SshLog);

        var result = await DydoAsync("archive", "branch", "topic");

        result.AssertSuccess();
        Assert.Null(Ref("refs/heads/topic"));
        var id = Assert.Single(ArchiveIds());
        Assert.Equal(remote, RemoteRefs());
        Assert.False(Pushed(), "the run pushed to the remote");
        Assert.Contains(GitHub.Calls(), call => call.Contains("repos/" + Slug));
        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        Assert.Equal(tip, Ref("refs/heads/topic"));
    }
}
