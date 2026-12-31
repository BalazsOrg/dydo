namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;
using DynaDocs.Services;

[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public abstract class LiveGitHubCaseBase : GitHubCaseBase
{
    private readonly List<string> _reached = [];

    protected IReadOnlyList<string> Reached => _reached;

    protected (string Tip, string? Tree) LiveTopic(bool worktree = false, string visibility = "public", bool fork = false, int forks = 0)
    {
        LiveRemote(visibility, fork, forks);
        string? tree = null;
        if (worktree)
            tree = Worktree("topic");
        else
            Branch("topic");
        Git("push", "-q", "origin", "topic");
        return (Git("rev-parse", "refs/heads/topic"), tree);
    }

    protected (string Tip, string? Tree) LiveLocalTopic(bool worktree = false, string visibility = "public")
    {
        LiveRemote(visibility, false, 0);
        var tree = worktree ? Worktree("topic") : null;
        if (!worktree)
            Branch("topic");
        return (Git("rev-parse", "refs/heads/topic"), tree);
    }

    protected string LiveRemoteOnlyTopic()
    {
        LiveRemote("public", false, 0);
        var tip = RemoteOnlyCommit(Git("rev-parse", "main"), "work on topic, pushed from elsewhere");
        PushElsewhere(tip);
        return tip;
    }

    protected void Metadata(string visibility = "public", bool fork = false, int forks = 0, string id = RepoId) =>
        GitHub.Repository(Slug, visibility, fork, forks, id);

    protected void LiveOwn(JsonArray nodes)
    {
        GitHub.Answer("own", "first", FakeGitHub.Listing(RepoId, Slug, "topic", FakeGitHub.LiveOid, associated: false, Last(nodes)));
        GitHub.AnswerAbsent("own", "first", FakeGitHub.Listing(RepoId, Slug, "topic", null, associated: false, Last(nodes.DeepClone().AsArray())));
    }

    protected void LiveHeads(JsonArray nodes)
    {
        GitHub.Answer("heads", "first", FakeGitHub.Listing(RepoId, Slug, "topic", FakeGitHub.LiveOid, associated: true, Last(nodes)));
        GitHub.AnswerAbsent("heads", "first", FakeGitHub.Listing(RepoId, Slug, "topic", null, associated: true, Last([])));
    }

    protected Task<CommandResult> RunAsync(string point, Action change, params string[] args) =>
        WatchAsync(name =>
        {
            if (name == point && Reached.Count(n => n == point) == 1)
                change();
        }, args);

    protected async Task<CommandResult> WatchAsync(Action<string> at, params string[] args)
    {
        _reached.Clear();
        var dependencies = new SafeDeleteDependencies
        {
            Checkpoint = name =>
            {
                _reached.Add(name);
                at(name);
            },
        };
        return await ArchiveWithAsync(dependencies, args);
    }

    protected static string[] Target(string? tree) => tree == null ? ["branch", "topic"] : ["worktree", tree];

    protected string? RemoteTopic() => RefIn(Bare, "refs/heads/topic");

    protected void PushElsewhere(string commit) => GitIn(Bare, "update-ref", "refs/heads/topic", commit);

    protected string RemoteOnlyCommit(string parent, string message) =>
        GitIn(Bare, "commit-tree", GitIn(Bare, "rev-parse", parent + "^{tree}"), "-p", parent, "-m", message);

    protected bool Holds(string commit) => GitRunner.Run(TestDir, "cat-file", "-e", commit + "^{commit}").Ok;

    protected void AssertStoppedWithTheArchive(CommandResult result, string point, string why)
    {
        Assert.True(result.ExitCode == 2, $"{why}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Contains(point, Reached);
        Assert.Single(ArchiveIds());
    }

    protected void AssertLocalKept(string tip, string? tree)
    {
        Assert.Equal(tip, Ref("refs/heads/topic"));
        if (tree == null)
            return;
        Assert.True(File.Exists(Path.Combine(tree, "topic.txt")), "the worktree's files are gone");
        Assert.Contains(tree.Replace('\\', '/'), Git("worktree", "list", "--porcelain").Replace('\\', '/'));
    }

    private void LiveRemote(string visibility, bool fork, int forks)
    {
        Origin();
        GitHub.Target(Slug, "topic");
        Metadata(visibility, fork, forks);
        GitHub.Live();
        LiveHeads([]);
        LiveOwn([]);
    }
}
