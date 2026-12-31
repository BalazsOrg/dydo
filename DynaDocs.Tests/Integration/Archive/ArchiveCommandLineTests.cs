namespace DynaDocs.Tests.Integration.Archive;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ArchiveCommandLineTests : ArchiveCaseBase
{
    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (the usage forms and their options)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (the usage forms and their options)")]
    [InlineData(new[] { "archive", "--help" }, new[] { "branch", "worktree", "list", "restore" })]
    [InlineData(new[] { "archive", "branch", "--help" }, new[] { "--remote", "--dry-run" })]
    [InlineData(new[] { "archive", "worktree", "--help" }, new[] { "--remote", "--dry-run" })]
    [InlineData(new[] { "archive", "list", "--help" }, new string[0])]
    [InlineData(new[] { "archive", "restore", "--help" }, new[] { "--branch", "--path", "--remote" })]
    public async Task Help_NamesEveryFormAndOption_AndChangesNothing(string[] args, string[] names)
    {
        var before = State();
        var result = await DydoAsync(args);

        result.AssertSuccess();
        foreach (var name in names)
            Assert.Matches(new Regex(@"(^|\s)" + Regex.Escape(name) + @"(\s|$|,)", RegexOptions.Multiline), result.Stdout);
        Assert.Equal(before, State());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-utilities.md Exit Codes (1 for a validation error); dydo-commands-worktrees.md dydo archive usage")]
    [Trait("Job", "contract: dydo-commands-utilities.md Exit Codes (1 for a validation error); dydo-commands-worktrees.md dydo archive usage")]
    [InlineData("archive")]
    [InlineData("archive", "branch")]
    [InlineData("archive", "worktree")]
    [InlineData("archive", "restore")]
    [InlineData("archive", "branch", "topic", "--frobnicate")]
    [InlineData("archive", "list", "extra")]
    [InlineData("archive", "restore", "some-id", "--path")]
    [InlineData("archive", "branch", "topic", "--remote")]
    public async Task UsageErrors_ExitOneAndChangeNothing(params string[] args)
    {
        Branch("topic");
        var before = State();

        var result = await DydoAsync(args);

        result.AssertExitCode(1);
        Assert.Equal(before, State());
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-utilities.md Exit Codes (2 for a tool error); dydo-commands-worktrees.md dydo archive (refusals delete nothing)")]
    [Trait("Job", "contract: dydo-commands-utilities.md Exit Codes (2 for a tool error); dydo-commands-worktrees.md dydo archive (refusals delete nothing)")]
    [InlineData("invalid branch name", new[] { "archive", "branch", "bad..name" })]
    [InlineData("branch on no side", new[] { "archive", "branch", "absent" })]
    [InlineData("unregistered worktree", new[] { "archive", "worktree", "not-a-tree" })]
    [InlineData("unknown archive id", new[] { "archive", "restore", "20261217T000000Z-unknown" })]
    [InlineData("id climbing out of the archive root and back into an entry", new[] { "archive", "restore", "../safe-delete-archive/{id}" })]
    [InlineData("restore branch name invalid", new[] { "archive", "restore", "{id}", "--branch", "bad..name" })]
    [InlineData("remote not configured", new[] { "archive", "branch", "topic", "--remote", "nowhere" })]
    public async Task ToolErrors_ExitTwoAndChangeNothing(string why, string[] args)
    {
        Branch("topic");
        if (args[1] == "restore")
        {
            Branch("kept");
            (await DydoAsync("archive", "branch", "kept")).AssertSuccess();
            var id = ArchiveIds().Single();
            args = [.. args.Select(a => a.Replace("{id}", id, StringComparison.Ordinal))];
        }
        var before = State();

        var result = await DydoAsync(args);

        Assert.True(result.ExitCode == 2, $"{why}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(before, State());
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (with no upstream and no origin, two remotes require --remote)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (with no upstream and no origin, two remotes require --remote)")]
    public async Task AmbiguousRemote_AsksForRemote_AndTheNamedRemoteIsUsed()
    {
        GitHubRemote("first", "owner/first");
        GitHubRemote("second", "owner/second");
        var tip = Branch("topic");
        var before = State();

        var ambiguous = await DydoAsync("archive", "branch", "topic", "--dry-run");

        ambiguous.AssertExitCode(2);
        Assert.Contains("--remote", ambiguous.Stdout + ambiguous.Stderr);
        Assert.Equal(before, State());
        Assert.Empty(GitHub.Calls());

        GitHub.NoOpenPullRequests("owner/second", "topic", null);
        var named = await DydoAsync("archive", "branch", "topic", "--remote", "second", "--dry-run");

        named.AssertSuccess();
        Assert.Equal(tip, Ref("refs/heads/topic"));
        var asked = GitHub.Calls().SelectMany(call => call).Where(a => a.StartsWith("repos/", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(asked);
        Assert.All(asked, repository => Assert.Equal("repos/owner/second", repository));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md archive branch and archive worktree --dry-run (intent and estimates; no fetch, archive or purge)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive branch and archive worktree --dry-run (intent and estimates; no fetch, archive or purge)")]
    [InlineData("branch")]
    [InlineData("worktree")]
    public async Task DryRun_PrintsIntentAndEstimates_AndChangesNothing(string kind)
    {
        string target;
        Dictionary<string, string>? files = null;
        if (kind == "branch")
        {
            Branch("topic");
            target = "topic";
        }
        else
        {
            target = Worktree("topic");
            File.WriteAllText(Path.Combine(target, "untracked.txt"), "not committed\n");
            files = Files(target);
        }
        var before = State();

        var result = await DydoAsync("archive", kind, target, "--dry-run");

        result.AssertSuccess();
        Assert.Contains(target, result.Stdout);
        Assert.Matches(@"\d", result.Stdout);
        Assert.Contains("proof", result.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, State());
        Assert.False(Directory.Exists(ArchiveRoot), "a dry run created the archive root");
        if (files != null)
            Assert.Equal(files, Files(target));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (dry-run fetches nothing and labels missing remote-object estimates unknown/lower-bound)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (dry-run fetches nothing and labels missing remote-object estimates unknown/lower-bound)")]
    public async Task DryRun_WithARemoteAheadOfTheCheckout_FetchesNothing()
    {
        var bare = GitHubRemote("origin", "owner/repo");
        Branch("topic");
        Git("push", "-q", "-u", "origin", "topic");
        var elsewhere = Path.Combine(Host.Scratch, "elsewhere");
        GitIn(Host.Scratch, "clone", "-q", "--branch", "topic", bare, elsewhere);
        var remoteOnly = CommitIn(elsewhere, "remote-only.txt", "pushed from another clone\n", "remote only");
        GitIn(elsewhere, "push", "-q", "origin", "topic");
        GitHub.NoOpenPullRequests("owner/repo", "topic", remoteOnly);
        var before = State();
        File.Delete(Host.SshLog);

        var result = await DydoAsync("archive", "branch", "topic", "--dry-run");

        result.AssertSuccess();
        Assert.Contains("unknown", result.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.Matches(new Regex("lower[- ]bound", RegexOptions.IgnoreCase), result.Stdout);
        Assert.Equal(before, State());
        Assert.False(GitRunner.Run(TestDir, "cat-file", "-e", remoteOnly).Ok, "the remote-only commit reached the checkout");
        Assert.Equal(remoteOnly, GitIn(bare, "rev-parse", "refs/heads/topic"));
        Assert.DoesNotContain(File.ReadAllLines(Host.SshLog), line => line.StartsWith("git-receive-pack", StringComparison.Ordinal));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive, archive list, archive restore (exit 0; the archive identity a user lists and restores)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive, archive list, archive restore (exit 0; the archive identity a user lists and restores)")]
    [InlineData("branch")]
    [InlineData("worktree")]
    public async Task ArchiveListRestore_ExitZero_AndTheIdentityLeadsBack(string kind)
    {
        string target;
        Dictionary<string, string>? files = null;
        string tip;
        if (kind == "branch")
        {
            tip = Branch("topic");
            target = "topic";
        }
        else
        {
            target = Worktree("topic");
            tip = GitIn(target, "rev-parse", "HEAD");
            File.WriteAllText(Path.Combine(target, "untracked.txt"), "not committed\n");
            files = Files(target);
        }

        (await DydoAsync("archive", kind, target)).AssertSuccess();

        Assert.Null(Ref("refs/heads/topic"));
        if (files != null)
            Assert.False(Directory.Exists(target), "the worktree was not removed");
        var id = Assert.Single(ArchiveIds());

        var list = await DydoAsync("archive", "list");
        list.AssertSuccess();
        Assert.Contains(id, list.Stdout);

        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        if (files != null)
        {
            Assert.Equal(files, Files(target));
            Assert.Equal(tip, GitIn(target, "rev-parse", "HEAD"));
        }
        else
        {
            Assert.Equal(tip, Ref("refs/heads/topic"));
        }
        Assert.Equal([id], ArchiveIds());
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md archive list (exit 0; listing never creates or purges)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive list (exit 0; listing never creates or purges)")]
    public async Task List_WithNoArchives_SucceedsAndCreatesNothing()
    {
        var before = State();

        var result = await DydoAsync("archive", "list");

        result.AssertSuccess();
        Assert.Equal(before, State());
        Assert.False(Directory.Exists(Path.Combine(TestDir, ".git", "dydo")), "listing created dydo's folder in the git directory");
    }
}
