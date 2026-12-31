namespace DynaDocs.Tests.Integration.Archive;

using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveRemoteChoiceTests : GitHubCaseBase
{
    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (with no upstream: origin, else the sole remote)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (with no upstream: origin, else the sole remote)")]
    [InlineData("origin", new[] { "backup", "origin" })]
    [InlineData("mirror", new[] { "mirror" })]
    public async Task NoUpstream_ChoosesOrigin_ElseTheSoleRemote(string chosen, string[] remotes)
    {
        foreach (var remote in remotes)
            GitHubRemote(remote, "owner/" + remote);
        var tip = Branch("topic");
        GitHub.Target("owner/" + chosen, "topic");
        GitHub.Repository("owner/" + chosen, id: RepoId);
        GitHub.Answer("own", "first", FakeGitHub.Listing(RepoId, "owner/" + chosen, "topic", null, associated: false, Last([])));
        File.Delete(Host.SshLog);

        var result = await DydoAsync("archive", "branch", "topic", "--dry-run");

        result.AssertSuccess();
        Assert.Equal(tip, Ref("refs/heads/topic"));
        var asked = GitHub.Calls().SelectMany(call => call).Where(a => a.StartsWith("repos/", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(asked);
        Assert.All(asked, repository => Assert.Equal("repos/owner/" + chosen, repository));
        var served = File.ReadAllLines(Host.SshLog);
        Assert.Contains($"git-upload-pack 'owner/{chosen}.git'", served);
        Assert.Equal(remotes.Where(remote => remote != chosen).Select(remote => $"git-upload-pack 'owner/{remote}.git'"),
            served.Where(line => !line.EndsWith($"'owner/{chosen}.git'", StringComparison.Ordinal)));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (the upstream chooses only the remote; only the same-name ref is targeted; a differently named upstream is reported as kept)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (the upstream chooses only the remote; only the same-name ref is targeted; a differently named upstream is reported as kept)")]
    public async Task Upstream_ChoosesOnlyTheRemote_AndItsDifferentlyNamedRefIsKept()
    {
        GitHubRemote("origin", Slug);
        var team = GitHubRemote("team", "team/repo");
        Git("push", "-q", "team", "main:refs/heads/integration-line");
        Branch("topic");
        Git("config", "branch.topic.remote", "team");
        Git("config", "branch.topic.merge", "refs/heads/integration-line");
        GitHub.Target("team/repo", "topic");
        GitHub.Repository("team/repo", id: "R_team");
        GitHub.Answer("own", "first", FakeGitHub.Listing("R_team", "team/repo", "topic", null, associated: false, Last([])));
        var kept = GitIn(team, "for-each-ref", "--format=%(refname) %(objectname)");
        File.Delete(Host.SshLog);

        var result = await DydoAsync("archive", "branch", "topic");

        result.AssertSuccess();
        Assert.Null(Ref("refs/heads/topic"));
        Assert.Single(ArchiveIds());
        Assert.Contains("integration-line", result.Stdout);
        Assert.Equal(kept, GitIn(team, "for-each-ref", "--format=%(refname) %(objectname)"));
        var served = File.ReadAllLines(Host.SshLog);
        Assert.Contains("git-upload-pack 'team/repo.git'", served);
        Assert.Equal($"git-upload-pack '{Slug}.git'", Assert.Single(served, line => line != "git-upload-pack 'team/repo.git'"));
        var refs = GitHub.Calls().SelectMany(call => call).Where(a => a.StartsWith("qualifiedName=", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(refs);
        Assert.All(refs, asked => Assert.Equal("qualifiedName=refs/heads/topic", asked));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("archive branch's fetch went into the checkout's submodules by the user's settings, and pruned a tag never pushed")]
    [Trait("Job", "trap: DYD-4092 archive branch's fetch went into the checkout's submodules by the user's settings, and pruned a tag never pushed")]
    public async Task TheFetch_LeavesTheCheckoutsSubmodulesAlone()
    {
        PublishedTopic();
        Git("switch", "-q", "-c", "work");
        var library = Path.Combine(Host.Scratch, "library.git");
        GitIn(Host.Scratch, "clone", "-q", "--bare", TestDir, library);
        var submodule = Path.Combine(TestDir, "lib");
        GitIn(Host.Scratch, "clone", "-q", library, submodule);
        File.WriteAllText(Path.Combine(TestDir, ".gitmodules"), $"[submodule \"lib\"]\n\tpath = lib\n\turl = {library}\n");
        Git("config", "submodule.lib.url", library);
        Git("-c", "advice.addEmbeddedRepo=false", "add", ".gitmodules", "lib");
        Git("commit", "-q", "-m", "add the library");
        GitIn(submodule, "tag", "mine", GitIn(submodule, "commit-tree", "-m", "mine", "HEAD^{tree}"));
        foreach (var (key, value) in new[] { ("protocol.file.allow", "always"), ("remote.origin.fetch", "+refs/tags/*:refs/tags/*") })
            GitIn(submodule, "config", key, value);
        Git("config", "fetch.recurseSubmodules", "true");
        Git("config", "fetch.prune", "true");

        await DydoAsync("archive", "branch", "topic");

        Assert.Single(ArchiveIds());
        Assert.Contains("mine", GitIn(submodule, "tag", "--list"));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (the remote's live default and feature/* branches are protected)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (the remote's live default and feature/* branches are protected)")]
    [InlineData("the remote's default is topic")]
    [InlineData("the remote's default is unborn, so it cannot be shown to differ")]
    [InlineData("a feature/* branch")]
    public async Task ProtectedRemoteBranch_IsRefused_AndKept(string row)
    {
        var branch = "topic";
        if (row.StartsWith("a feature", StringComparison.Ordinal))
        {
            branch = "feature/topic";
            var tip = Published(branch);
            GitHub.Target(Slug, branch);
            GitHub.Repository(Slug, id: RepoId);
            GitHub.Answer("heads", "first", FakeGitHub.Listing(RepoId, Slug, branch, tip, associated: true, Last([])));
            GitHub.Answer("own", "first", FakeGitHub.Listing(RepoId, Slug, branch, tip, associated: false, Last([])));
        }
        else
        {
            PublishedTopic();
            GitIn(Bare, "symbolic-ref", "HEAD", row.Contains("unborn", StringComparison.Ordinal) ? "refs/heads/never-made" : "refs/heads/topic");
        }

        await AssertRefusedAsync(row, "archive", "branch", branch);
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (feature/* protection is the remote's: a local repository needs no remote)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (feature/* protection is the remote's: a local repository needs no remote)")]
    public async Task LocalFeatureBranch_WithNoRemote_IsArchived()
    {
        Branch("feature/topic");

        var result = await DydoAsync("archive", "branch", "feature/topic");

        result.AssertSuccess();
        Assert.Null(Ref("refs/heads/feature/topic"));
        Assert.Single(ArchiveIds());
        Assert.Empty(GitHub.Calls());
    }
}
