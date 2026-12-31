namespace DynaDocs.Tests.Integration.Archive;

using System.Text;
using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveGitHubTests : GitHubCaseBase
{
    public static TheoryData<string> FailedLookups =>
    [
        "gh exits nonzero", "gh is not installed", "the answer is not JSON", "the answer is not UTF-8",
        "a field has the wrong type", "a field is missing", "a count is fractional", "GraphQL reports errors",
        "the remote is not on GitHub",
    ];

    public static TheoryData<string> OutsideAuthority =>
    [
        "internal visibility", "a private fork", "a private repository with forks",
        "the private flag disagrees with the visibility", "an unknown visibility",
        "the canonical name differs from the remote's", "a negative fork count", "GraphQL names another repository",
    ];

    public static TheoryData<string> OpenPullRequests =>
    [
        "a PR from topic into main", "a PR from topic into the upstream repository", "a PR from topic into another fork",
        "a PR into topic", "a PR into topic on the listing's second page",
    ];

    public static TheoryData<string> InconsistentPullRequests =>
    [
        "a closed PR in the open listing", "a head repository whose id and name disagree",
        "a PR of another repository in this repository's listing",
    ];

    public static TheoryData<string> Proved =>
    [
        "public with no open PR", "a public fork with forks", "private, no fork and no forks", "a fork's same-named branch has a PR into main",
        "unrelated PRs over two pages",
    ];

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (gh must establish complete eligibility; offline, failed or unsupported lookups retain the target)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (gh must establish complete eligibility; offline, failed or unsupported lookups retain the target)")]
    [MemberData(nameof(FailedLookups))]
    public async Task FailedOrUnsupportedLookup_KeepsTheTarget(string row)
    {
        if (row == "the remote is not on GitHub")
        {
            Published("topic", "git.example.org");
            await AssertRefusedAsync(row, "archive", "branch", "topic");
            Assert.Empty(GitHub.Calls());
            return;
        }
        var tip = PublishedTopic();
        var metadata = new JsonObject
        {
            ["node_id"] = RepoId, ["full_name"] = Slug, ["visibility"] = "public",
            ["private"] = false, ["fork"] = false, ["forks_count"] = 0,
        };
        switch (row)
        {
            case "gh exits nonzero": GitHub.Answer("metadata", "first", metadata, exit: 1); break;
            case "gh is not installed": File.Delete(Path.Combine(Host.Bin, "gh")); break;
            case "the answer is not JSON": GitHub.AnswerBytes("metadata", "first", Encoding.UTF8.GetBytes("<html>unavailable</html>")); break;
            case "the answer is not UTF-8":
                metadata["description"] = "broken byte: ~";
                var bytes = Encoding.UTF8.GetBytes(metadata.ToJsonString());
                bytes[Array.IndexOf(bytes, (byte)'~')] = 0xff;
                GitHub.AnswerBytes("metadata", "first", bytes);
                break;
            case "a field has the wrong type": metadata["private"] = "no"; GitHub.Answer("metadata", "first", metadata); break;
            case "a field is missing": metadata.Remove("fork"); GitHub.Answer("metadata", "first", metadata); break;
            case "a count is fractional": metadata["forks_count"] = 0.5; GitHub.Answer("metadata", "first", metadata); break;
            case "GraphQL reports errors":
                var listing = FakeGitHub.Listing(RepoId, Slug, "topic", tip, associated: false, Last([]));
                listing["errors"] = new JsonArray(new JsonObject { ["message"] = "something went wrong" });
                GitHub.Answer("own", "first", listing);
                break;
        }

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (private only under closed-world authority: fork=false, forks_count=0, consistent visibility and identity; internal, private forks and private repositories with forks refuse)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (private only under closed-world authority: fork=false, forks_count=0, consistent visibility and identity; internal, private forks and private repositories with forks refuse)")]
    [MemberData(nameof(OutsideAuthority))]
    public async Task RepositoryOutsideClosedWorldAuthority_KeepsTheTarget(string row)
    {
        var tip = PublishedTopic();
        var metadata = new JsonObject
        {
            ["node_id"] = RepoId, ["full_name"] = Slug, ["visibility"] = "private",
            ["private"] = true, ["fork"] = false, ["forks_count"] = 0,
        };
        switch (row)
        {
            case "internal visibility": metadata["visibility"] = "internal"; break;
            case "a private fork": metadata["fork"] = true; break;
            case "a private repository with forks": metadata["forks_count"] = 2; break;
            case "the private flag disagrees with the visibility": metadata["visibility"] = "public"; break;
            case "an unknown visibility": metadata["visibility"] = "secret"; break;
            case "the canonical name differs from the remote's": metadata["full_name"] = "owner/renamed"; break;
            case "a negative fork count": metadata["visibility"] = "public"; metadata["private"] = false; metadata["forks_count"] = -1; break;
            case "GraphQL names another repository":
                foreach (var kind in new[] { "heads", "own" })
                {
                    var listing = FakeGitHub.Listing(RepoId, Slug, "topic", tip, associated: kind == "heads", Last([]));
                    listing["data"]!["repository"]!["id"] = "R_other";
                    GitHub.Answer(kind, "first", listing);
                }
                break;
        }
        GitHub.Answer("metadata", "first", metadata);

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (open PR heads and bases are protected: the exact ref's head associations, into upstream and other forks too, and the repository's own head/base listings)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (open PR heads and bases are protected: the exact ref's head associations, into upstream and other forks too, and the repository's own head/base listings)")]
    [MemberData(nameof(OpenPullRequests))]
    public async Task OpenPullRequest_ProtectsTheBranch(string row)
    {
        var tip = PublishedTopic();
        switch (row)
        {
            case "a PR from topic into main": Heads(tip, Last([Pull("PR_1", "topic", "main")])); break;
            case "a PR from topic into the upstream repository":
                Heads(tip, Last([Pull("PR_1", "topic", "main", baseRepo: new(UpstreamId, UpstreamSlug))]));
                break;
            case "a PR from topic into another fork":
                Heads(tip, Last([Pull("PR_1", "topic", "main", baseRepo: new(ForkId, ForkSlug))]));
                break;
            case "a PR into topic": Own(tip, Last([Pull("PR_1", "work", "topic")])); break;
            case "a PR into topic on the listing's second page":
                Own(tip, FakeGitHub.Page([Pull("PR_1", "work", "main")], 2, "c1", hasNext: true));
                Own(tip, FakeGitHub.Page([Pull("PR_2", "other-work", "topic")], 2, "c2", hasNext: false), "c1");
                break;
        }

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (incomplete or error responses refuse)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (incomplete or error responses refuse)")]
    [MemberData(nameof(InconsistentPullRequests))]
    public async Task InconsistentPullRequest_KeepsTheTarget(string row)
    {
        var tip = PublishedTopic();
        var pull = row switch
        {
            "a closed PR in the open listing" => Pull("PR_1", "work", "main", state: "CLOSED"),
            "a head repository whose id and name disagree" => Pull("PR_1", "work", "main", headRepo: new(ForkId, Slug)),
            _ => Pull("PR_1", "work", "main", baseRepo: new(UpstreamId, UpstreamSlug)),
        };
        Own(tip, Last([pull]));

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (public, forks or not: complete head and own listings with no PR using the ref; private: closed-world authority; either is eligible)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (public, forks or not: complete head and own listings with no PR using the ref; private: closed-world authority; either is eligible)")]
    [MemberData(nameof(Proved))]
    public async Task CompleteEligibility_LetsTheRunProceed(string row)
    {
        var tip = PublishedTopic();
        switch (row)
        {
            case "a public fork with forks": Eligible(tip, fork: true, forks: 12); break;
            case "private, no fork and no forks": Eligible(tip, "private"); break;
            case "a fork's same-named branch has a PR into main":
                Own(tip, Last([Pull("PR_1", "topic", "main", headRepo: new(ForkId, ForkSlug))]));
                break;
            case "unrelated PRs over two pages":
                Own(tip, FakeGitHub.Page([Pull("PR_1", "work", "main")], 2, "c1", hasNext: true));
                Own(tip, FakeGitHub.Page([Pull("PR_2", "other-work", "main")], 2, "c2", hasNext: false), "c1");
                break;
        }

        var result = await AssertEligibleAsync(row);

        Assert.Contains("origin", result.Stdout);
        if (row == "unrelated PRs over two pages")
            Assert.Contains(GitHub.Calls(), call => call.Contains("endCursor=c1"));
    }
}
