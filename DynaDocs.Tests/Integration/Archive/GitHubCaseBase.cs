namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;

/// <summary>
/// An archive case whose answer GitHub decides: <c>topic</c>, one commit off main, beside a remote
/// <c>origin</c> at <c>git@github.com:owner/repo.git</c> that the fake ssh serves, and the fake gh
/// scripted for that repository and <c>refs/heads/topic</c>. A row starts from an answer that
/// establishes eligibility (public, no fork, no open pull request) and changes one thing. The
/// repository ids, slugs and pull requests are the case's own data, in the shapes GitHub documents.
/// </summary>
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

    /// <summary>The bare repository origin's URL leads to.</summary>
    protected string Bare => _bare ?? throw new InvalidOperationException("The case has no remote.");

    /// <summary>topic pushed to origin as <c>refs/heads/topic</c>, with eligible answers; returns its tip.</summary>
    protected string PublishedTopic()
    {
        var tip = Published("topic");
        Eligible(tip);
        return tip;
    }

    /// <summary><paramref name="branch"/> pushed to an origin at <paramref name="host"/>, with no answer scripted; returns its tip.</summary>
    protected string Published(string branch, string host = "github.com")
    {
        Origin(host);
        var tip = Branch(branch);
        Git("push", "-q", "origin", branch);
        return tip;
    }

    /// <summary>topic on this machine only: origin has no <c>refs/heads/topic</c>. Eligible answers; returns its tip.</summary>
    protected string LocalTopic()
    {
        Origin();
        var tip = Branch("topic");
        Eligible(null);
        return tip;
    }

    /// <summary>The remote origin at <c>git@&lt;host&gt;:owner/repo.git</c>, served from <see cref="Bare"/>, with main pushed.</summary>
    protected void Origin(string host = "github.com") => _bare = GitHubRemote("origin", Slug, host);

    /// <summary>A repository of <paramref name="visibility"/>, topic at <paramref name="oid"/> (absent when null), and no open pull request.</summary>
    protected void Eligible(string? oid, string visibility = "public", bool fork = false, int forks = 0)
    {
        GitHub.Target(Slug, "topic");
        GitHub.Repository(Slug, visibility, fork, forks, RepoId);
        Heads(oid, Last([]));
        Own(oid, Last([]));
    }

    /// <summary>The answer for one page of the exact ref's associatedPullRequests.</summary>
    protected void Heads(string? oid, JsonObject page, string at = "first") =>
        GitHub.Answer("heads", at, FakeGitHub.Listing(RepoId, Slug, "topic", oid, associated: true, page));

    /// <summary>The answer for one page of the repository's own pullRequests.</summary>
    protected void Own(string? oid, JsonObject page, string at = "first") =>
        GitHub.Answer("own", at, FakeGitHub.Listing(RepoId, Slug, "topic", oid, associated: false, page));

    /// <summary>A complete single page: every node, its count, and no next page.</summary>
    protected static JsonObject Last(JsonArray nodes, string cursor = "last") =>
        FakeGitHub.Page(nodes, nodes.Count, nodes.Count == 0 ? null : cursor, hasNext: false);

    /// <summary>
    /// An open pull request from <paramref name="head"/> into <paramref name="baseName"/>, head and base
    /// in this repository unless named, in the GraphQL shape the lookup asks for.
    /// </summary>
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

    /// <summary>A repository as a pull request names it: GitHub's node id and its owner/name.</summary>
    protected readonly record struct Repo(string Id, string Slug);

    /// <summary>This case's own repository.</summary>
    protected static readonly Repo Here = new(RepoId, Slug);

    /// <summary>The bare remote's refs, each with its object.</summary>
    protected string RemoteRefs() => GitIn(Bare, "for-each-ref", "--format=%(refname) %(objectname)");

    /// <summary>Whether any call the fake ssh served since the log was cleared pushed to a remote.</summary>
    protected bool Pushed() =>
        File.Exists(Host.SshLog) && File.ReadAllLines(Host.SshLog).Any(line => line.StartsWith("git-receive-pack", StringComparison.Ordinal));

    /// <summary>
    /// A real <c>dydo archive &lt;args&gt;</c> that must refuse: exit 2, with the checkout, its archive
    /// root and the remote as they were, and nothing pushed.
    /// </summary>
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

    /// <summary>
    /// A dry run of <c>dydo archive branch topic</c> that must find topic eligible: exit 0, nothing
    /// changed, and GitHub asked about this repository.
    /// </summary>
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
