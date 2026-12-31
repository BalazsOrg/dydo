namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Commands;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardRoutesPrReadyTreeTests
{
    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready checks the current directory's tree, or the tree at <path>")]
    [Trait("Job", "contract: delivery dydo pr-ready checks the current directory's tree, or the tree at <path>")]
    [InlineData("no path, cwd dirty", 1)]
    [InlineData("no path, cwd clean, another tree dirty", 0)]
    [InlineData("path to a clean tree, cwd dirty", 0)]
    [InlineData("path to a dirty tree, cwd clean", 1)]
    [InlineData("relative path to a clean tree, cwd dirty", 0)]
    [InlineData("path to a folder in the tree, untracked file at its root", 1)]
    [InlineData("path to a clean worktree of a dirty tree", 0)]
    public void TheTreeChecked_IsTheCurrentDirectoryOrThePath(string form, int exit)
    {
        using var row = new GuardRoutesPrReadyCase();
        var clone = row.Clone("clone");
        var args = new List<string> { "pr-ready" };
        switch (form)
        {
            case "no path, cwd dirty":
                row.Write(row.Tree, "wip.txt", "w\n");
                break;
            case "no path, cwd clean, another tree dirty":
                row.Write(clone, "wip.txt", "w\n");
                break;
            case "path to a clean tree, cwd dirty":
                row.Write(row.Tree, "wip.txt", "w\n");
                args.Add(clone);
                break;
            case "path to a dirty tree, cwd clean":
                row.Write(clone, "wip.txt", "w\n");
                args.Add(clone);
                break;
            case "relative path to a clean tree, cwd dirty":
                row.Write(row.Tree, "wip.txt", "w\n");
                args.Add(Path.Combine("..", "clone"));
                break;
            case "path to a folder in the tree, untracked file at its root":
                row.Write(row.Tree, "wip.txt", "w\n");
                args.Add(Path.Combine(row.Tree, "dydo"));
                break;
            case "path to a clean worktree of a dirty tree":
                var worktree = Path.Combine(row.Scratch, "wt");
                row.Git(row.Tree, "worktree", "add", "-q", "-b", "topic", worktree);
                row.Git(worktree, "push", "-q", "-u", "origin", "topic");
                row.Write(row.Tree, "wip.txt", "w\n");
                args.Add(worktree);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(form), form, null);
        }

        var run = row.Run([.. args]);

        if (exit == 0) run.AssertReady();
        else run.AssertNotReady(1);
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready refuses staged, unstaged and untracked files, one not-ready line each")]
    [Trait("Job", "contract: delivery dydo pr-ready refuses staged, unstaged and untracked files, one not-ready line each")]
    public void StagedUnstagedAndUntracked_AreEachAProblem()
    {
        using var row = new GuardRoutesPrReadyCase();
        row.Write(row.Tree, "staged.txt", "s\n");
        row.Git(row.Tree, "add", "staged.txt");
        row.Write(row.Tree, "dydo/index.md", "# Changed\n");
        row.Write(row.Tree, "new.txt", "n\n");

        var run = row.Run("pr-ready");

        run.AssertNotReady(3);
        Assert.Contains(run.NotReady, line => line.Contains("staged.txt"));
        Assert.Contains(run.NotReady, line => line.Contains("dydo/index.md"));
        Assert.Contains(run.NotReady, line => line.Contains("new.txt"));
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("a staged rename's source entry was read as a change of its own")]
    [Trait("Job", "trap: a staged rename's source entry was read as a change of its own")]
    public void AStagedRename_IsOneProblem()
    {
        using var row = new GuardRoutesPrReadyCase();
        row.Git(row.Tree, "mv", "dydo/index.md", "dydo/renamed.md");

        var run = row.Run("pr-ready");

        run.AssertNotReady(1);
        Assert.Contains("dydo/renamed.md", run.NotReady[0]);
    }

    [Theory]
    [Feature("dydo"), IntegrationTest(typeof(PrReadyCommand)), Trap("an unstaged rename's source crashed pr-ready or appeared as a phantom change")]
    [Trait("Job", "trap: DYD-4849 git add -N after a rename left a second path that pr-ready read as a status")]
    [InlineData("a")]
    [InlineData("long-old-name")]
    public void AnUnstagedRename_ReportsOnlyTheDestination(string source)
    {
        using var row = new GuardRoutesPrReadyCase(before: docs => docs.WriteFile(source, "start\n"));
        File.Move(row.Docs.At(source), row.Docs.At("another name"));
        row.Git(row.Tree, "add", "-N", "another name");

        var run = row.Run("pr-ready");

        run.AssertNotReady(1);
        Assert.Equal("not ready: unstaged changes: another name", run.NotReady[0]);
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready, a body file in dydo/agents/workspace/ is no untracked file")]
    [Trait("Job", "contract: delivery dydo pr-ready, a body file in dydo/agents/workspace/ is no untracked file")]
    public void ABodyFileInTheWorkspace_IsNoUntrackedFile()
    {
        using var row = new GuardRoutesPrReadyCase(initialised: true);
        var body = Path.Combine("dydo", "agents", "workspace", "pr-body-DYD-1.md");
        row.Write(row.Tree, body,
            "Closes DYD-1.\n\n## Independent review\n\nPASS - rubric/type: code; candidate abcdef0; base def0123; review DYD-9\n");

        var run = row.Run("pr-ready", "--body", body);

        run.AssertReady();
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready refuses a HEAD with no upstream or one that differs from it")]
    [Trait("Job", "contract: delivery dydo pr-ready refuses a HEAD with no upstream or one that differs from it")]
    [InlineData("no upstream")]
    [InlineData("ahead")]
    [InlineData("behind")]
    [InlineData("diverged")]
    public void HeadWithoutItsUpstream_IsNotReady(string state)
    {
        using var row = new GuardRoutesPrReadyCase();
        if (state == "no upstream") row.Git(row.Tree, "switch", "-q", "-c", "local-only");
        if (state is "behind" or "diverged")
        {
            var clone = row.Clone("clone");
            row.Write(clone, "theirs.txt", "t\n");
            row.Commit(clone, "theirs");
            row.Git(clone, "push", "-q");
            row.Git(row.Tree, "fetch", "-q");
        }
        if (state is "ahead" or "diverged")
        {
            row.Write(row.Tree, "ours.txt", "o\n");
            row.Commit(row.Tree, "ours");
        }

        var run = row.Run("pr-ready");

        run.AssertNotReady(1);
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready reads the local remote-tracking refs and fetches nothing")]
    [Trait("Job", "contract: delivery dydo pr-ready reads the local remote-tracking refs and fetches nothing")]
    public void AMovedOrigin_IsNotFetched()
    {
        using var row = GuardRoutesPrReadyCase.Explained();
        var clone = row.Clone("clone");
        row.Write(clone, "theirs.txt", "t\n");
        row.Commit(clone, "theirs");
        row.Git(clone, "push", "-q");
        row.Git(clone, "push", "-q", "origin", "feature:base");
        var theirs = row.Git(clone, "rev-parse", "HEAD").Text.Trim();
        var refsBefore = row.Git(row.Tree, "for-each-ref").Text;

        var run = row.Run("pr-ready");

        run.AssertReady();
        Assert.Equal(refsBefore, row.Git(row.Tree, "for-each-ref").Text);
        Assert.False(row.TryGit(row.Tree, "cat-file", "-e", theirs).Ok, "the origin's new commit was fetched");
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready, a path outside a git work tree is a problem")]
    [Trait("Job", "contract: delivery dydo pr-ready, a path outside a git work tree is a problem")]
    [InlineData(true)]
    [InlineData(false)]
    public void OutsideAGitWorkTree_IsNotReady(bool asPath)
    {
        using var row = new GuardRoutesPrReadyCase();
        var plain = row.OutsideGit();

        var run = asPath ? row.Run("pr-ready", plain) : row.RunIn(plain, "pr-ready");

        run.AssertNotReady(1);
    }

    [Theory]
    [Feature("dydo"), IntegrationTest(typeof(PrReadyCommand)), Trap("a folder that is not there, or a missing git, ended pr-ready in a stack trace")]
    [Trait("Job", "trap: DYD-4236 pr-ready names a missing folder or a missing git as its one problem")]
    [InlineData("no-such-folder", false, "no-such-folder is not inside a git work tree")]
    [InlineData(".", true, "git could not start: no git on PATH; the tree was not checked")]
    public void WhereGitGivesNoAnswer_IsOneProblem(string path, bool withoutGit, string problem)
    {
        using var row = new GuardRoutesPrReadyCase();

        var run = withoutGit ? row.RunWithoutGit("pr-ready", path) : row.Run("pr-ready", path);

        run.AssertNotReady(1);
        Assert.EndsWith(problem, run.NotReady[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", run.Output);
    }

    [Theory]
    [Feature("dydo"), IntegrationTest(typeof(TokenLimitCommand)), Trap("token-limit called a project no work tree when only git was missing")]
    [Trait("Job", "trap: DYD-4236 token-limit tells a missing folder from a missing git")]
    [InlineData("no-such-folder", false, "no-such-folder is not inside a git work tree")]
    [InlineData(".", true, "git could not start: no git on PATH; the tree was not checked")]
    public void TokenLimit_SaysWhichIsMissing(string path, bool withoutGit, string problem)
    {
        using var row = new GuardRoutesPrReadyCase();

        var run = withoutGit ? row.RunWithoutGit("token-limit", path) : row.Run("token-limit", path);

        Assert.True(run.Code == 2, run.Describe);
        Assert.EndsWith(problem, run.Stderr.Trim(), StringComparison.Ordinal);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("a malformed dydo.json read as absent let pr-ready call the tree ready")]
    [Trait("Job", "trap: DYD-1743 a malformed dydo.json read as absent let pr-ready call the tree ready")]
    [InlineData("dydo")]
    [InlineData("manual")]
    public void AnUnparsableDydoJson_IsOneProblem(string root)
    {
        using var row = new GuardRoutesPrReadyCase();
        row.Write(row.Tree, Path.Combine(root, "index.md"), "# Index\n");
        row.Write(row.Tree, "dydo/notes.md", "# Notes\n");
        row.Write(row.Tree, "dydo.json", $$"""{"structure": {"root": "{{root}}"},""");
        row.Commit(row.Tree, "malformed config");
        row.Git(row.Tree, "push", "-q");

        var run = row.Run("pr-ready");

        run.AssertNotReady(1);
        Assert.Contains("dydo.json", run.NotReady[0]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("pr-ready's token-limit gate takes a valid enclosing dydo.json, and passes over a broken one with a warning")]
    [Trait("Job", "contract: DYD-4699 1 and 2 (pr-ready's token-limit gate takes a valid enclosing dydo.json, and passes over a broken one with a warning)")]
    [InlineData("""{"structure": {"root": "dydo"}, "tokenLimit": {"tokens": 100}}""", 1, "over the 100-token limit")]
    [InlineData("""{"structure": {"root": "dydo"},""", 0, "warning: ")]
    public void AnEnclosingRepositorysDydoJson_CountsOnlyWhereItCanBeRead(string enclosing, int exit, string said)
    {
        using var row = new GuardRoutesPrReadyCase();
        var nested = row.NestedRepository("vendor/lib");
        PushedRepository.AddTarget(nested);
        row.Write(nested, "docs/index.md", "# Index\n" + new string('x', 1200));
        row.Commit(nested, "docs");
        row.Git(nested, "push", "-q");
        row.Write(row.Tree, "dydo.json", enclosing);

        var run = row.Run("pr-ready", nested);

        Assert.True(run.Code == exit && run.Output.Contains(said), run.Describe);
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("a broken dydo.json above a nested repository turned the refusal over that repository's own unreadable document into a warning that blamed the file above")]
    [Trait("Job", "trap: DYD-4711 a broken dydo.json above a nested repository turned the refusal over that repository's own unreadable document into a warning that blamed the file above")]
    public void ABrokenDydoJsonAbove_DoesNotHideANestedRepositorysOwnUnreadableDocument()
    {
        using var row = new GuardRoutesPrReadyCase();
        var nested = row.NestedRepository("vendor/lib");
        row.Write(nested, "docs/index.md", "# Index\n");
        row.Write(nested, "docs/held.md", "# Held\n");
        row.Commit(nested, "docs");
        row.Git(nested, "push", "-q");
        PushedRepository.AddTarget(nested);
        row.Write(row.Tree, "dydo.json", """{"structure": {"root": "dydo"},""");

        using var held = new FileStream(Path.Combine(nested, "docs", "held.md"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var run = row.Run("pr-ready", nested);

        Assert.True(run.Code == 1, run.Describe);
        Assert.Contains(run.NotReady, line => line.Contains("held.md"));
        Assert.DoesNotContain("another repository", run.Output);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Trap("a dydo.json pr-ready could not open ended the run in the CLI's error handler, without one not-ready line")]
    [Trait("Job", "trap: DYD-1791 a dydo.json pr-ready could not open ended the run in the CLI's error handler, without one not-ready line")]
    [InlineData("held open by another program")]
    [InlineData("without read permission")]
    public void AnUnreadableDydoJson_LeavesEveryNotReadyLine(string how)
    {
        using var row = new GuardRoutesPrReadyCase();
        row.Write(row.Tree, "wip.txt", "w\n");
        var config = Path.Combine(row.Tree, "dydo.json");

        PrReadyRun run;
        if (how == "without read permission")
        {
            if (OperatingSystem.IsWindows()) return;
            var mode = File.GetUnixFileMode(config);
            File.SetUnixFileMode(config, UnixFileMode.None);
            try { run = row.Run("pr-ready"); }
            finally { File.SetUnixFileMode(config, mode); }
        }
        else
        {
            using var held = new FileStream(config, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            run = row.Run("pr-ready");
        }

        Assert.True(run.Code == 1, run.Describe);
        Assert.Contains(run.NotReady, line => line.Contains("wip.txt"));
        Assert.Contains(run.NotReady, line => line.Contains("dydo.json"));
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready prints each problem as one not-ready line on stderr and exits 1")]
    [Trait("Job", "contract: delivery dydo pr-ready prints each problem as one not-ready line on stderr and exits 1")]
    public void EveryProblem_IsListed()
    {
        using var row = new GuardRoutesPrReadyCase();
        row.Write(row.Tree, "staged.txt", "s\n");
        row.Git(row.Tree, "add", "staged.txt");
        row.Write(row.Tree, "dydo/index.md", "# Changed\n");
        row.Write(row.Tree, "new.txt", "n\n");

        var run = row.Run("pr-ready", "--body", row.Body("nothing here\n"));

        run.AssertNotReady(5);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready prints one ready line and exits 0 when all hold")]
    [Trait("Job", "contract: delivery dydo pr-ready prints one ready line and exits 0 when all hold")]
    [InlineData(false)]
    [InlineData(true)]
    public void AllHolding_PrintsOneReadyLine(bool withBody)
    {
        using var row = new GuardRoutesPrReadyCase();
        string[] args = withBody
            ? ["pr-ready", "--body", row.Body("Closes DYD-1.\n\n## Independent review\n\nPASS - rubric/type: code; candidate abcdef0; base def0123; review DYD-9\n")]
            : ["pr-ready"];

        var run = row.Run(args);

        run.AssertReady();
    }

    [Fact]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready --base, explains: warnings never affect readiness")]
    [Trait("Job", "contract: delivery dydo pr-ready --base, explains: warnings never affect readiness")]
    public void AWarning_IsNoProblem()
    {
        using var row = GuardRoutesPrReadyCase.Explained();
        row.Write(row.Tree, "Services/Auth/Login.cs", "changed");
        row.Commit(row.Tree, "change explained code");
        row.Git(row.Tree, "push", "-q");
        row.Write(row.Tree, "wip.txt", "w\n");

        var run = row.Run("pr-ready");

        run.AssertNotReady(1);
        Assert.Contains("wip.txt", run.NotReady[0]);
        Assert.Contains(GuardRoutesPrReadyCase.StaleWarning, run.Output);
    }

    [Theory]
    [Feature("dydo.guard.routes"), EndToEndTest, Contract("delivery dydo pr-ready <path> --base, the warnings are the checked tree's")]
    [Trait("Job", "contract: delivery dydo pr-ready <path> --base, the warnings are the checked tree's")]
    [InlineData(false)]
    [InlineData(true)]
    public void WarningsForAPath_AreThatTreesWarnings(bool withBase)
    {
        using var row = GuardRoutesPrReadyCase.Explained();
        var clone = row.Clone("clone", target: false);
        Assert.False(row.TryGit(clone, "rev-parse", "--verify", "-q", "refs/remotes/origin/HEAD").Ok,
            "the calling clone must have no origin/HEAD, so only the checked tree's base resolves");
        row.Write(row.Tree, "Services/Auth/Login.cs", "changed");
        row.Commit(row.Tree, "change explained code");
        row.Git(row.Tree, "push", "-q");
        string[] args = withBase ? ["pr-ready", row.Tree, "--base", "seed"] : ["pr-ready", row.Tree];

        var run = row.RunIn(clone, args);

        run.AssertReady();
        Assert.Contains(GuardRoutesPrReadyCase.StaleWarning, run.Output);
        Assert.Contains("Services/Auth/Login.cs", run.Output);
    }
}
