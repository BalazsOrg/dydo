namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;

[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public abstract class GitHubCaseBase : ArchiveCaseBase
{
    protected const string Slug = "owner/repo";
    protected const string RepoId = "R_repo";
    protected const string UpstreamSlug = "upstream/repo";
    protected const string UpstreamId = "R_upstream";
    protected const string ForkSlug = "someone/repo";
    protected const string ForkId = "R_someone";

    private string? _bare;

    protected string Bare => _bare ?? throw new InvalidOperationException("The case has no remote.");

    protected string PublishedTopic()
    {
        var tip = Published("topic");
        Eligible(tip);
        return tip;
    }

    protected string Published(string branch, string host = "github.com")
    {
        Origin(host);
        var tip = Branch(branch);
        Git("push", "-q", "origin", branch);
        return tip;
    }

    protected string LocalTopic()
    {
        Origin();
        var tip = Branch("topic");
        Eligible(null);
        return tip;
    }

    protected void Origin(string host = "github.com") => _bare = GitHubRemote("origin", Slug, host);

    protected void Eligible(string? oid, string visibility = "public", bool fork = false, int forks = 0)
    {
        GitHub.Target(Slug, "topic");
        GitHub.Repository(Slug, visibility, fork, forks, RepoId);
        Heads(oid, Last([]));
        Own(oid, Last([]));
    }

    protected void Heads(string? oid, JsonObject page, string at = "first") =>
        GitHub.Answer("heads", at, FakeGitHub.Listing(RepoId, Slug, "topic", oid, associated: true, page));

    protected void Own(string? oid, JsonObject page, string at = "first") =>
        GitHub.Answer("own", at, FakeGitHub.Listing(RepoId, Slug, "topic", oid, associated: false, page));

    protected static JsonObject Last(JsonArray nodes, string cursor = "last") =>
        FakeGitHub.Page(nodes, nodes.Count, nodes.Count == 0 ? null : cursor, hasNext: false);

    protected static JsonObject Pull(string id, string head, string baseName, Repo? headRepo = null, Repo? baseRepo = null, string state = "OPEN")
    {
        var (headId, headSlug) = headRepo ?? Here;
        var (baseId, baseSlug) = baseRepo ?? Here;
        return new()
        {
            ["id"] = id, ["state"] = state,
            ["headRefName"] = head, ["headRefOid"] = "1111111111111111111111111111111111111111",
            ["headRepository"] = new JsonObject { ["id"] = headId, ["nameWithOwner"] = headSlug },
            ["baseRefName"] = baseName,
            ["baseRepository"] = new JsonObject { ["id"] = baseId, ["nameWithOwner"] = baseSlug },
            ["repository"] = new JsonObject { ["id"] = baseId, ["nameWithOwner"] = baseSlug },
        };
    }

    protected readonly record struct Repo(string Id, string Slug);

    protected static readonly Repo Here = new(RepoId, Slug);

    protected string RemoteRefs() => GitIn(Bare, "for-each-ref", "--format=%(refname) %(objectname)");

    protected bool Pushed() =>
        File.Exists(Host.SshLog) && File.ReadAllLines(Host.SshLog).Any(line => line.StartsWith("git-receive-pack", StringComparison.Ordinal));

    protected async Task AssertRefusedAsync(string why, params string[] args)
    {
        var before = State();
        var remote = RemoteRefs();
        File.Delete(Host.SshLog);

        var result = await DydoAsync(args);

        Assert.True(result.ExitCode == 2, $"{why}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(before, State());
        Assert.Equal(remote, RemoteRefs());
        Assert.False(Pushed(), $"{why}: the refused run pushed");
    }

    protected async Task<CommandResult> AssertEligibleAsync(string why)
    {
        var before = State();
        var remote = RemoteRefs();

        var result = await DydoAsync("archive", "branch", "topic", "--dry-run");

        Assert.True(result.ExitCode == 0, $"{why}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(before, State());
        Assert.Equal(remote, RemoteRefs());
        Assert.Contains(GitHub.Calls(), call => call.Contains("repos/" + Slug));
        return result;
    }
}
