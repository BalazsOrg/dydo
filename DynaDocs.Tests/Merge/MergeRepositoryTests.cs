namespace DynaDocs.Tests.Merge;

using DynaDocs.Services.Merge;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// Which repository <c>dydo merge</c> talks to (dydo/reference/dydo-commands-delivery.md, Repository;
/// DR 061 §2): the one the <c>origin</c> remote of the located project's checkout names, as
/// HOST/OWNER/REPO, from a checkout whose git top level is the <c>dydo.json</c> folder, whatever
/// <c>GH_REPO</c>, <c>GH_HOST</c> or an inherited <c>GIT_*</c> variable says.
/// </summary>
[Collection("Integration")]
public sealed class MergeRepositoryTests : IDisposable
{
    private readonly MergeScenario _s = new();

    public void Dispose() => _s.Dispose();

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("origin names HOST/OWNER/REPO; gh talks to that host")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Repository (origin names HOST/OWNER/REPO; gh talks to that host)")]
    [InlineData("https://github.com/acme/widgets.git", "github.com")]
    [InlineData("https://github.com/acme/widgets", "github.com")]
    [InlineData("https://github.com/acme/widgets.git/", "github.com")]
    [InlineData("https://x-access-token:secret@github.com/acme/widgets.git", "github.com")]
    [InlineData("http://ghe.example.com:8080/acme/widgets", "ghe.example.com")]
    [InlineData("git@github.com:acme/widgets.git", "github.com")]
    [InlineData("GitHub.com:acme/widgets", "github.com")]
    [InlineData("ssh://git@github.com/acme/widgets.git", "github.com")]
    [InlineData("ssh://git@ghe.example.com:2222/acme/widgets", "ghe.example.com")]
    public void OriginsUrl_NamesTheHostAndTheRepository(string url, string host)
    {
        Git(_s.Root, "remote", "set-url", "origin", url);

        var (exit, _, stderr) = _s.Merge(dryRun: true);

        Assert.True(exit == 0, stderr);
        Assert.Equal(host, _s.Host);
        Assert.All(_s.GitHub.Calls, call => Assert.StartsWith(Repo, call.Path));
        Assert.DoesNotContain("secret", stderr);
    }

    // git resolves origin's URL as it would fetch it, url.<base>.insteadOf included.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the repository origin names, as git resolves it")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Repository (the repository origin names, as git resolves it)")]
    public void AnInsteadOfRewrite_IsTheUrlOriginNames()
    {
        Git(_s.Root, "config", "url.https://github.com/.insteadOf", "gh:");
        Git(_s.Root, "remote", "set-url", "origin", "gh:acme/widgets");

        var (exit, _, stderr) = _s.Merge(dryRun: true);

        Assert.True(exit == 0, stderr);
        Assert.Equal("github.com", _s.Host);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an origin naming no HOST/OWNER/REPO refuses before GitHub is asked")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Repository (an origin naming no HOST/OWNER/REPO refuses before GitHub is asked)")]
    [InlineData(null)]
    [InlineData("C:/repositories/widgets.git")]
    [InlineData("/srv/git/widgets.git")]
    [InlineData("file:///srv/git/widgets.git")]
    [InlineData("https://github.com/acme")]
    [InlineData("https://github.com/acme/widgets/tree/main")]
    public void AnOriginThatNamesNoRepository_IsRefused(string? url)
    {
        if (url == null)
            Git(_s.Root, "remote", "remove", "origin");
        else
            Git(_s.Root, "remote", "set-url", "origin", url);

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.StartsWith("refused: ", stderr, StringComparison.Ordinal);
        Assert.Contains("has no origin remote naming HOST/OWNER/REPO", stderr);
        Assert.Null(_s.Host);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("an origin on an SSH alias host is a tool error, exit 2")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (an origin on an SSH alias host is a tool error, exit 2)")]
    [InlineData("git@work-gh:acme/widgets.git")]
    [InlineData("ssh://git@work-gh/acme/widgets.git")]
    public void AnOriginOnAnSshAliasHost_IsAToolError(string url)
    {
        Git(_s.Root, "remote", "set-url", "origin", url);

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(2, exit);
        Assert.StartsWith("error: origin's host work-gh is an SSH alias dydo merge cannot resolve", stderr);
        Assert.Null(_s.Host);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("gh unable to reach GitHub is a tool error, exit 2, nothing written")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (gh unable to reach GitHub is a tool error, exit 2, nothing written)")]
    [InlineData("https://github.com/acme/widgets.git", false)]
    [InlineData("git@github.com-work:acme/widgets.git", true)]
    public void GhThatCannotReachGitHub_IsAToolError(string url, bool ssh)
    {
        Git(_s.Root, "remote", "set-url", "origin", url);
        _s.GitHub.On("GET", Pulls, Reply(0));

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(2, exit);
        Assert.StartsWith("error: could not read PR #7", stderr);
        Assert.Equal(ssh, stderr.Contains("point origin at the real host"));
        Assert.Empty(_s.GitHub.Writes);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the checkout's git top level must be the dydo.json folder")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Repository (the checkout's git top level must be the dydo.json folder)")]
    [InlineData("outside any project")]
    [InlineData("a repository nested in the project")]
    [InlineData("a dydo.json below the git top level")]
    public void AnythingButTheProjectsOwnCheckout_IsRefused(string where)
    {
        string directory;
        switch (where)
        {
            case "outside any project":
                directory = _s.Scratch("bare");
                Git(directory, "init");
                Git(directory, "remote", "add", "origin", "https://github.com/acme/widgets.git");
                break;
            case "a repository nested in the project":
                directory = Directory.CreateDirectory(Path.Combine(_s.Root, "vendor", "lib")).FullName;
                Git(directory, "init");
                Git(directory, "remote", "add", "origin", "https://github.com/mallory/lib.git");
                break;
            default:
                directory = Directory.CreateDirectory(Path.Combine(_s.Root, "sub")).FullName;
                File.WriteAllText(Path.Combine(directory, "dydo.json"), "{}\n");
                break;
        }

        var (exit, _, stderr) = _s.Merge(directory: directory);

        Assert.Equal(1, exit);
        Assert.StartsWith("refused: no dydo project here; run dydo merge from a checkout of the project's repository", stderr);
        Assert.Null(_s.Host);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the located project: a folder inside the checkout finds it")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Repository (the located project: a folder inside the checkout finds it)")]
    public void AFolderInsideTheCheckout_FindsTheProject()
    {
        var (exit, _, stderr) = _s.Merge(dryRun: true, directory: Directory.CreateDirectory(Path.Combine(_s.Root, "src", "deep")).FullName);

        Assert.True(exit == 0, stderr);
        Assert.Equal("github.com", _s.Host);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("git runs without inherited GIT_* variables; gh without GH_REPO and GH_HOST")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Repository (git runs without inherited GIT_* variables; gh without GH_REPO and GH_HOST)")]
    [InlineData("GIT_DIR")]
    [InlineData("GIT_WORK_TREE")]
    [InlineData("GH_REPO")]
    [InlineData("GH_HOST")]
    public void AnEnvironmentPointingElsewhere_ChangesNothing(string variable)
    {
        var elsewhere = _s.Scratch("elsewhere");
        Git(elsewhere, "init");
        Git(elsewhere, "remote", "add", "origin", "https://evil.example/mallory/evil.git");
        var value = variable switch
        {
            "GIT_DIR" => Path.Combine(elsewhere, ".git"),
            "GIT_WORK_TREE" => elsewhere,
            "GH_REPO" => "mallory/evil",
            _ => "evil.example"
        };
        var inherited = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, value);
        try
        {
            var (exit, _, stderr) = _s.Merge(dryRun: true);
            var gh = GhApi.StartInfo("gh", "github.com", "GET", Pulls, hasBody: false);

            Assert.True(exit == 0, stderr);
            Assert.Equal("github.com", _s.Host);
            Assert.All(_s.GitHub.Calls, call => Assert.StartsWith(Repo, call.Path));
            Assert.Equal(["api", Pulls, "--hostname", "github.com", "--method", "GET", "--include"], gh.ArgumentList);
            Assert.False(gh.Environment.ContainsKey("GH_REPO"));
            Assert.False(gh.Environment.ContainsKey("GH_HOST"));
        }
        finally
        {
            // GH_HOST is not one the scenario swaps, so the runner's own value comes back (DYD-3339).
            Environment.SetEnvironmentVariable(variable, inherited);
        }
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Contract("the PR must be in origin's repository")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge Repository (the PR must be in origin's repository)")]
    [InlineData("in another repository")]
    [InlineData("no such PR")]
    public void APrOutsideOriginsRepository_IsRefused(string pull)
    {
        if (pull == "no such PR")
            _s.GitHub.On("GET", Pulls, Reply(404, """{ "message": "Not Found" }"""));
        else
            _s.PullJson["base"]!["repo"]!["full_name"] = "acme/gadgets";

        var (exit, _, stderr) = _s.Merge();

        Assert.Equal(1, exit);
        Assert.StartsWith("refused: PR #7 is not a pull request in github.com/acme/widgets", stderr);
        Assert.Empty(_s.GitHub.Writes);
    }
}
