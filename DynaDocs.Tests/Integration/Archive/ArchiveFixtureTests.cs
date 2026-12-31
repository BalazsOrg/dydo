namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text.Json.Nodes;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ArchiveFixtureTests : ArchiveCaseBase
{
    public static TheoryData<string> HostVariables =>
    [
        "BASH_ENV", "ENV", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", "XDG_CACHE_HOME",
        "http_proxy", "https_proxy", "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "all_proxy", "NO_PROXY", "no_proxy",
        "GH_TOKEN", "GITHUB_TOKEN", "GH_HOST", "GH_REPO", "GH_ENTERPRISE_TOKEN", "SSH_AUTH_SOCK", "T3CODE_HOME",
        "GIT_DIR", "GIT_SSH_COMMAND", "GIT_CONFIG_GLOBAL",
    ];

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a changed untracked .gitignore leaves Git status and diffs unchanged")]
    [Trait("Job", "trap: DYD-3542 (a changed untracked .gitignore leaves Git status and diffs unchanged)")]
    public void Snapshot_SeesChangedIgnoreRules_EvenOnDetachedHead()
    {
        Git("switch", "-q", "--detach");
        var path = Path.Combine(TestDir, ".gitignore");
        File.WriteAllText(path, "*.log\n");
        var before = TreeState.Of(TestDir);

        Git("branch", "another");
        Assert.Equal(before, TreeState.Of(TestDir));
        File.WriteAllText(path, "*.tmp\n");
        Assert.NotEqual(before, TreeState.Of(TestDir));
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("file comparisons skipped .github alongside the linked worktree's .git file")]
    [Trait("Job", "trap: DYD-3542 (file comparisons skipped .github alongside the linked worktree's .git file)")]
    public void FileComparison_IncludesGitHubFiles_AndOmitsTheGitLink()
    {
        var tree = Worktree("topic");
        var folder = Directory.CreateDirectory(Path.Combine(tree, ".github"));
        File.WriteAllText(Path.Combine(folder.FullName, "owners"), "abc");

        var files = Files(tree);

        Assert.DoesNotContain(".git", files.Keys);
        Assert.Equal("YWJj", files[Path.Combine(".github", "owners")]);
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("file comparisons followed links and missed different links to identical bytes")]
    [Trait("Job", "trap: DYD-3641 (file comparisons followed links and missed different links to identical bytes)")]
    public void FileComparison_RecordsTheLinkInsteadOfItsTargetBytes()
    {
        var left = Directory.CreateDirectory(Path.Combine(Host.Scratch, "left")).FullName;
        var right = Directory.CreateDirectory(Path.Combine(Host.Scratch, "right")).FullName;
        var first = Path.Combine(Host.Scratch, "first");
        var second = Path.Combine(Host.Scratch, "second");
        File.WriteAllText(first, "abc");
        File.WriteAllText(second, "abc");
        File.CreateSymbolicLink(Path.Combine(left, ".gitignore"), first);
        File.CreateSymbolicLink(Path.Combine(right, ".gitignore"), second);

        var before = Files(left);
        Assert.NotEqual(before[".gitignore"], Files(right)[".gitignore"]);
        File.WriteAllText(first, "changed");
        Assert.Equal(before, Files(left));

        File.WriteAllText(Path.Combine(right, "ordinary"), "abc");
        File.CreateSymbolicLink(Path.Combine(left, "dangling"), Path.Combine(Host.Scratch, "missing"));
        Assert.NotEqual(before[".gitignore"], Files(right)["ordinary"]);
        Assert.Contains("dangling", Files(left).Keys);
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a similarly named tag satisfied a missing branch lookup")]
    [Trait("Job", "trap: DYD-3642 (a similarly named tag satisfied a missing branch lookup)")]
    public void Ref_OnlyObservesTheExactBranchWhenATagSharesItsName()
    {
        const string branch = "refs/heads/topic";
        Git("update-ref", "refs/tags/refs/heads/topic", "HEAD");
        Assert.Null(Ref(branch));
        Git("update-ref", "refs/heads/group/child", "HEAD");
        Assert.Null(Ref("refs/heads/group"));

        var tip = Commit("topic.txt", "work\n", "new tip");
        Git("update-ref", branch, tip);
        Assert.Equal(tip, Ref(branch));
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a failed HEAD read looked like an empty snapshot field")]
    [Trait("Job", "trap: DYD-3542 (a failed HEAD read looked like an empty snapshot field)")]
    public void Snapshot_ReportsAnUnreadableHead()
    {
        var unborn = Path.Combine(Host.Scratch, "unborn");
        Git("init", "-q", "-b", "main", unborn);

        var failure = Assert.Throws<InvalidOperationException>(() => TreeState.Of(unborn));

        Assert.Contains("HEAD", failure.Message);
        Assert.Contains(unborn, failure.Message);
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a ref that cannot resolve to a commit looked absent")]
    [Trait("Job", "trap: DYD-3542 (a ref that cannot resolve to a commit looked absent)")]
    public void Ref_OnlyReportsAbsenceForAMissingRef()
    {
        const string name = "refs/test/topic";
        Assert.Equal(Git("rev-parse", "HEAD"), Ref("refs/heads/main"));
        Assert.Null(Ref(name));
        Git("update-ref", name, Git("rev-parse", "HEAD:README.md"));

        var failure = Assert.Throws<InvalidOperationException>(() => Ref(name));

        Assert.Contains(name, failure.Message);
        Assert.Contains(TestDir, failure.Message);
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Contract("hermetic (the fake gh is the only gh, answers by request and page, refuses the unscripted)")]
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

    [SkippableTheory]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Contract("hermetic (the fake gh, like GitHub, answers only for the repository and ref it was asked about)")]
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

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Contract("hermetic (a GitHub remote is a bare repository the case serves; no ssh on PATH)")]
    [Trait("Job", "contract: DYD-3322 hermetic (a GitHub remote is a bare repository the case serves; no ssh on PATH)")]
    public void GitHubRemote_IsServedFromTheCase()
    {
        var bare = GitHubRemote("origin", "owner/repo");

        Assert.Equal("git@github.com:owner/repo.git", Git("remote", "get-url", "origin"));
        Assert.Equal(GitIn(bare, "rev-parse", "refs/heads/main"), Git("ls-remote", "origin", "refs/heads/main").Split('\t')[0]);
        Assert.Equal(["git-receive-pack 'owner/repo.git'", "git-upload-pack 'owner/repo.git'"], File.ReadAllLines(Host.SshLog));
        Assert.Null(ArchiveHost.FindOnPath("ssh", Environment.GetEnvironmentVariable("PATH")));
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Contract("hermetic (git reads the case's own config, not the user's)")]
    [Trait("Job", "contract: DYD-3322 hermetic (git reads the case's own config, not the user's)")]
    public void Git_ReadsTheScratchConfig()
    {
        Assert.Equal(Host.Home, Environment.GetEnvironmentVariable("HOME"));
        Assert.Equal("main", Git("config", "--global", "--get", "init.defaultBranch"));
        Assert.Equal("false", Git("config", "--get", "commit.gpgsign"));
        Assert.StartsWith("file:" + Path.Combine(Host.Home, ".gitconfig"), Git("config", "--show-origin", "--get", "user.email"));
    }

    [SkippableFact]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Contract("hermetic (a GitHub remote that git would push elsewhere is refused before the first push)")]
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

    [SkippableTheory]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Contract("hermetic (each host variable that reaches git, gh, ssh, a shell, a proxy or T3 is cleared)")]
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

    [SkippableTheory]
    [Feature("dydo.archive"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Contract("hermetic (a fixture folder PATH cannot carry, or one the T3 policy retains, is refused before allocating)")]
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
