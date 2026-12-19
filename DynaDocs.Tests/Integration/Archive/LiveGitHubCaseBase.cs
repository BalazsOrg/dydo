namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;
using DynaDocs.Services;

/// <summary>
/// An archive case whose remote ref really goes away: topic pushed to origin, and the fake gh in
/// live mode (<see cref="FakeGitHub.Live"/>), so GitHub's listings describe the ref the fake ssh
/// serves at every read. A real run deletes the ref through the fake ssh, and every later read sees
/// it gone, recreated or moved, as GitHub would; nothing is rewritten behind the run's back. A row
/// acts between two steps through the command's named checkpoints, and checks that the step it
/// acts at was reached, so it never passes because the run stopped earlier.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public abstract class LiveGitHubCaseBase : GitHubCaseBase
{
    private readonly List<string> _reached = [];

    /// <summary>The checkpoints the last <see cref="RunAsync"/> passed, in order.</summary>
    protected IReadOnlyList<string> Reached => _reached;

    /// <summary>
    /// topic, one commit off main, pushed to origin, with live eligible answers: a repository of
    /// <paramref name="visibility"/> and no open pull request. A worktree target when
    /// <paramref name="worktree"/>. Returns topic's tip and the worktree's path, or null.
    /// </summary>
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

    /// <summary>topic on this machine only, origin without it, and live eligible answers. Returns topic's tip and the worktree's path, or null.</summary>
    protected (string Tip, string? Tree) LiveLocalTopic(bool worktree = false, string visibility = "public")
    {
        LiveRemote(visibility, false, 0);
        var tree = worktree ? Worktree("topic") : null;
        if (!worktree)
            Branch("topic");
        return (Git("rev-parse", "refs/heads/topic"), tree);
    }

    /// <summary>topic on origin only, at a commit this checkout never held, with live eligible answers; returns that commit.</summary>
    protected string LiveRemoteOnlyTopic()
    {
        LiveRemote("public", false, 0);
        var tip = RemoteOnlyCommit(Git("rev-parse", "main"), "work on topic, pushed from elsewhere");
        PushElsewhere(tip);
        return tip;
    }

    /// <summary>The repository's metadata from GitHub's next read on.</summary>
    protected void Metadata(string visibility = "public", bool fork = false, int forks = 0, string id = RepoId) =>
        GitHub.Repository(Slug, visibility, fork, forks, id);

    /// <summary>The live answer for one page of the repository's own pull requests, from GitHub's next read on.</summary>
    protected void LiveOwn(JsonArray nodes)
    {
        GitHub.Answer("own", "first", FakeGitHub.Listing(RepoId, Slug, "topic", FakeGitHub.LiveOid, associated: false, Last(nodes)));
        GitHub.AnswerAbsent("own", "first", FakeGitHub.Listing(RepoId, Slug, "topic", null, associated: false, Last(nodes.DeepClone().AsArray())));
    }

    /// <summary>The live answer for one page of topic's associated pull requests, from GitHub's next read on.</summary>
    protected void LiveHeads(JsonArray nodes)
    {
        GitHub.Answer("heads", "first", FakeGitHub.Listing(RepoId, Slug, "topic", FakeGitHub.LiveOid, associated: true, Last(nodes)));
        GitHub.AnswerAbsent("heads", "first", FakeGitHub.Listing(RepoId, Slug, "topic", null, associated: true, Last([])));
    }

    /// <summary>
    /// A real <c>dydo archive &lt;args&gt;</c> through the command's seam, with
    /// <paramref name="change"/> made when the run reaches <paramref name="point"/>, once.
    /// </summary>
    protected Task<CommandResult> RunAsync(string point, Action change, params string[] args) =>
        WatchAsync(name =>
        {
            if (name == point && Reached.Count(n => n == point) == 1)
                change();
        }, args);

    /// <summary>A real <c>dydo archive &lt;args&gt;</c> through the command's seam, calling <paramref name="at"/> at every checkpoint it passes.</summary>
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

    /// <summary>The target's arguments: <c>branch topic</c>, or <c>worktree &lt;path&gt;</c>.</summary>
    protected static string[] Target(string? tree) => tree == null ? ["branch", "topic"] : ["worktree", tree];

    /// <summary>origin's topic, or null when origin has none.</summary>
    protected string? RemoteTopic()
    {
        var result = GitRunner.Run(Bare, "rev-parse", "-q", "--verify", "refs/heads/topic");
        return result.Ok ? result.Text.Trim() : null;
    }

    /// <summary>Sets origin's topic to <paramref name="commit"/> directly in the served repository, as another user's push would.</summary>
    protected void PushElsewhere(string commit) => GitIn(Bare, "update-ref", "refs/heads/topic", commit);

    /// <summary>A commit on top of <paramref name="parent"/> that exists only in the served repository.</summary>
    protected string RemoteOnlyCommit(string parent, string message) =>
        GitIn(Bare, "commit-tree", GitIn(Bare, "rev-parse", parent + "^{tree}"), "-p", parent, "-m", message);

    /// <summary>Whether the checkout's object store holds <paramref name="commit"/>.</summary>
    protected bool Holds(string commit) => GitRunner.Run(TestDir, "cat-file", "-e", commit + "^{commit}").Ok;

    /// <summary>The run stopped after verifying its archive: exit 2, one archive published, the step reached.</summary>
    protected void AssertStoppedWithTheArchive(CommandResult result, string point, string why)
    {
        Assert.True(result.ExitCode == 2, $"{why}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Contains(point, Reached);
        Assert.Single(ArchiveIds());
    }

    /// <summary>The local targets are all still here: topic at its tip, and the worktree registered with its files.</summary>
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
