namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text.Json.Nodes;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The archive area's base, proved where no area row can show it (DYD-3322 Done-when 5: every row
/// whose answer git or GitHub decides runs in its own checkout against a local fake, never a real
/// remote). The fake gh answers by request and page and nothing else; a GitHub remote is served
/// from the case; every host variable that would reach git, gh, ssh, a shell, a proxy or the T3
/// policy is cleared; and a fixture folder PATH cannot carry, or one the T3 policy retains, is
/// refused before anything is allocated.
/// </summary>
[Collection("Integration")]
public sealed class ArchiveFixtureTests : ArchiveCaseBase
{
    /// <summary>The ticket's named leaks and their kin, written here, apart from the base's own list.</summary>
    public static TheoryData<string> HostVariables =>
    [
        "BASH_ENV", "ENV", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", "XDG_CACHE_HOME",
        "http_proxy", "https_proxy", "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "all_proxy", "NO_PROXY", "no_proxy",
        "GH_TOKEN", "GITHUB_TOKEN", "GH_HOST", "GH_REPO", "GH_ENTERPRISE_TOKEN", "SSH_AUTH_SOCK", "T3CODE_HOME",
        "GIT_DIR", "GIT_SSH_COMMAND", "GIT_CONFIG_GLOBAL",
    ];

    [Fact]
    [Trait("Job", "contract: DYD-3322 hermetic (the fake gh is the only gh, answers by request and page, refuses the unscripted)")]
    public void FakeGh_AnswersByRequestAndPage_AndIsTheOnlyGh()
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        Assert.Equal(Host.Bin, path);
        Assert.Equal(Path.Combine(Host.Bin, "gh"), ArchiveHost.FindOnPath("gh", path));
        GitHub.Repository("owner/repo");
        GitHub.Answer("heads", "c2", FakeGitHub.Page([], 3, "c3", hasNext: true));

        var metadata = Gh("api", "--hostname", "github.com", "repos/owner/repo");
        var page = Gh("api", "graphql", "-f", "query=query { repository { ref { associatedPullRequests { totalCount } } } }", "-f", "owner=owner", "-f", "name=repo", "-f", "endCursor=c2");
        var unscripted = Gh("api", "graphql", "-f", "query=query { repository { pullRequests { totalCount } } }", "-f", "owner=owner", "-f", "name=repo", "-F", "endCursor=null");

        Assert.Equal(0, metadata.Exit);
        Assert.Equal("owner/repo", (string?)JsonNode.Parse(metadata.Out)!["full_name"]);
        Assert.Equal(0, page.Exit);
        Assert.Equal("c3", (string?)JsonNode.Parse(page.Out)!["pageInfo"]!["endCursor"]);
        Assert.Equal(98, unscripted.Exit);
        Assert.Equal(3, GitHub.Calls().Count);
        Assert.Equal("repos/owner/repo", GitHub.Calls()[0][^1]);
    }

    [Theory]
    [Trait("Job", "contract: DYD-3322 hermetic (the fake gh, like GitHub, answers only for the repository and ref it was asked about)")]
    [InlineData("the scripted repository and ref", 0, new[] { "api", "graphql", "-f", "query=query { repository { pullRequests { totalCount } } }", "-f", "owner=owner", "-f", "name=repo", "-f", "qualifiedName=refs/heads/topic", "-F", "endCursor=null" })]
    [InlineData("another repository's metadata", 98, new[] { "api", "--hostname", "github.com", "repos/owner/other" })]
    [InlineData("another owner", 98, new[] { "api", "graphql", "-f", "query=query { repository { pullRequests { totalCount } } }", "-f", "owner=someone", "-f", "name=repo", "-f", "qualifiedName=refs/heads/topic", "-F", "endCursor=null" })]
    [InlineData("another ref", 98, new[] { "api", "graphql", "-f", "query=query { repository { pullRequests { totalCount } } }", "-f", "owner=owner", "-f", "name=repo", "-f", "qualifiedName=refs/heads/main", "-F", "endCursor=null" })]
    [InlineData("no ref named", 98, new[] { "api", "graphql", "-f", "query=query { repository { pullRequests { totalCount } } }", "-f", "owner=owner", "-f", "name=repo", "-F", "endCursor=null" })]
    public void FakeGh_AnswersOnlyForTheScriptedRepositoryAndRef(string why, int exit, string[] args)
    {
        GitHub.NoOpenPullRequests("owner/repo", "topic", null);

        Assert.True(Gh(args).Exit == exit, why);
    }

    [Fact]
    [Trait("Job", "contract: DYD-3322 hermetic (a GitHub remote is a bare repository the case serves; no ssh on PATH)")]
    public void GitHubRemote_IsServedFromTheCase()
    {
        var bare = GitHubRemote("origin", "owner/repo");

        Assert.Equal("git@github.com:owner/repo.git", Git("remote", "get-url", "origin"));
        Assert.Equal(GitIn(bare, "rev-parse", "refs/heads/main"), Git("ls-remote", "origin", "refs/heads/main").Split('\t')[0]);
        Assert.Equal(["git-receive-pack 'owner/repo.git'", "git-upload-pack 'owner/repo.git'"], File.ReadAllLines(Host.SshLog));
        Assert.Null(ArchiveHost.FindOnPath("ssh", Environment.GetEnvironmentVariable("PATH")));
    }

    [Fact]
    [Trait("Job", "contract: DYD-3322 hermetic (git reads the case's own config, not the user's)")]
    public void Git_ReadsTheScratchConfig()
    {
        Assert.Equal(Host.Home, Environment.GetEnvironmentVariable("HOME"));
        Assert.Equal("main", Git("config", "--global", "--get", "init.defaultBranch"));
        Assert.Equal("false", Git("config", "--get", "commit.gpgsign"));
        Assert.StartsWith("file:" + Path.Combine(Host.Home, ".gitconfig"), Git("config", "--show-origin", "--get", "user.email"));
    }

    [Fact]
    [Trait("Job", "contract: DYD-3322 hermetic (a system git url rewrite reaches neither the case's git nor dydo's; a push stays in the case)")]
    public void SystemUrlRewrite_ReachesNoGitTheCaseStarts()
    {
        var bare = GitHubRemote("origin", "owner/repo");
        var (prefix, decoy) = Decoy();
        var system = Path.Combine(Host.Scratch, "system-gitconfig");
        File.WriteAllText(system, $"[url \"{prefix}\"]\n\tinsteadOf = git@github.com:\n\tpushInsteadOf = git@github.com:\n");
        Environment.SetEnvironmentVariable("GIT_CONFIG_SYSTEM", system);
        try
        {
            var start = new ProcessStartInfo(Host.RealGit) { WorkingDirectory = TestDir, RedirectStandardOutput = true, UseShellExecute = false };
            foreach (var arg in new[] { "remote", "get-url", "--push", "origin" })
                start.ArgumentList.Add(arg);
            using var real = Process.Start(start)!;
            var rewritten = real.StandardOutput.ReadToEnd().Trim();
            real.WaitForExit();
            Assert.Equal(decoy, rewritten);

            Assert.Equal(Path.Combine(Host.Bin, "git"), ArchiveHost.FindOnPath("git", Environment.GetEnvironmentVariable("PATH")));
            Assert.Equal("git@github.com:owner/repo.git", Git("remote", "get-url", "--push", "origin"));
            Assert.DoesNotContain(system, ConfigSourcesIn(TestDir));
            Git("push", "-q", "origin", "main:refs/heads/probe");

            Assert.Equal(Git("rev-parse", "main"), GitIn(bare, "rev-parse", "refs/heads/probe"));
            Assert.Equal("", GitIn(decoy, "for-each-ref"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_CONFIG_SYSTEM", null);
        }
    }

    [Fact]
    [Trait("Job", "contract: DYD-3322 hermetic (every config source git reads, the case's and dydo's, is a file inside the case)")]
    public void EveryGitConfigSource_IsInsideTheCase()
    {
        GitHubRemote("origin", "owner/repo");

        var sources = ConfigSourcesIn(TestDir);

        Assert.Equal(new[] { Path.Combine(Host.Home, ".gitconfig"), Path.Combine(TestDir, ".git", "config") }.Order(), sources.Order());
    }

    [Fact]
    [Trait("Job", "contract: DYD-3322 hermetic (a GitHub remote that git would push elsewhere is refused before the first push)")]
    public void RewrittenGitHubRemote_IsRefusedBeforeAnyPush()
    {
        var (prefix, decoy) = Decoy();
        Git("config", "--global", $"url.{prefix}.pushInsteadOf", "git@github.com:");

        var refusal = Assert.Throws<InvalidOperationException>(() => GitHubRemote("origin", "owner/repo"));

        Assert.Contains(decoy, refusal.Message);
        Assert.Equal("", GitIn(decoy, "for-each-ref"));
        Assert.Equal("", GitIn(Path.Combine(Host.Remotes, "github.com", "owner", "repo.git"), "for-each-ref"));
        Assert.False(File.Exists(Host.SshLog));
    }

    [Theory]
    [Trait("Job", "contract: DYD-3322 hermetic (each host variable that reaches git, gh, ssh, a shell, a proxy or T3 is cleared)")]
    [MemberData(nameof(HostVariables))]
    public void HostVariable_IsCleared(string name)
    {
        var saved = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, "hostile-" + name);
        try
        {
            using var host = new ArchiveHost(FixtureRoot.Path);
            Assert.True(host.Variables.TryGetValue(name, out var value), $"{name} is left as the host set it");
            Assert.Null(value);
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, saved);
        }
    }

    [Theory]
    [Trait("Job", "contract: DYD-3322 hermetic (a fixture folder PATH cannot carry, or one the T3 policy retains, is refused before allocating)")]
    [InlineData("holds:a-separator")]
    [InlineData(".t3/worktrees/project")]
    public void UnusableFixtureFolder_IsRefusedBeforeAllocating(string folder)
    {
        var parent = Path.Combine(Host.Scratch, "refused", folder);
        Directory.CreateDirectory(parent);

        var refusal = Assert.Throws<InvalidOperationException>(() => new ArchiveHost(parent).Dispose());

        Assert.Contains(parent, refusal.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent));
    }

    // A rewrite target inside the case, and the bare repository git@github.com:owner/repo.git would reach through it.
    private (string Prefix, string Bare) Decoy()
    {
        var prefix = Path.Combine(Host.Scratch, "decoy") + "/";
        var bare = prefix + "owner/repo.git";
        Directory.CreateDirectory(Path.GetDirectoryName(bare)!);
        GitIn(Host.Scratch, "init", "-q", "--bare", bare);
        return (prefix, bare);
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
