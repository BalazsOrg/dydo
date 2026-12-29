namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Commands;
using Dytest.TestTags;

/// <summary>
/// <c>dydo pr-ready</c> on a tree, as an agent runs it (dydo/reference/dydo-commands-pr-ready.md,
/// <c>dydo pr-ready</c>; guard-routes R17-R19, R21). Every row has its own checkout pushed to a local
/// bare origin. The body's PASS grammar is <see cref="GuardRoutesPrReadyBodyTests"/>.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesPrReadyTreeTests
{
    // R17: the current directory's tree, or the tree at <path>. "main" is the project, where the row
    // runs from; "clone" a second checkout of the same origin; "wt" a git worktree of main on its own
    // pushed branch.
    [Theory]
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

    // R17 with R10's rules: staged, unstaged and untracked files git does not ignore are each a
    // problem; R19: each prints its own not-ready line.
    [Fact]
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

    // git status -z lists a rename's source path as an entry of its own; read as a second entry it
    // made a staged and an unstaged change of a garbled name.
    [Fact]
    [Trait("Job", "trap: a staged rename's source entry was read as a change of its own")]
    public void AStagedRename_IsOneProblem()
    {
        using var row = new GuardRoutesPrReadyCase();
        row.Git(row.Tree, "mv", "dydo/index.md", "dydo/renamed.md");

        var run = row.Run("pr-ready");

        run.AssertNotReady(1);
        Assert.Contains("dydo/renamed.md", run.NotReady[0]);
    }

    // R17: the body file lives in dydo/agents/workspace/, which the project dydo init made ignores.
    [Fact]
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

    // R17 with R10's rules: HEAD must have an upstream and equal it.
    [Theory]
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

    // R17 and R21: the upstream and the --base target are the local remote-tracking refs; nothing is
    // fetched. The origin has moved past both, and the tree knows nothing of it.
    [Fact]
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

    // R18: a path outside a git work tree is a problem, given as <path> or as the current directory.
    [Theory]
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

    // R18: a folder that is not there holds no work tree, and with no git nobody can tell. Each is the one problem, as a
    // line of its own: both ended in a stack trace once a git that did not run counted as a tree with a problem.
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

    // R18, DYD-1743: committed and pushed, so only the config stands between the tree and ready. With
    // the docs under manual/ and a leftover dydo/ beside them, a config read as absent found the
    // fallback dydo/ for the changelog check and no docs for the warning scan, and called it ready.
    // R19: the one problem prints once, though two readers meet it.
    [Theory]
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

    // R19: every problem is listed, the tree's and the body's, on stderr; nothing claims ready.
    [Fact]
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

    // R19: when all hold, one ready line and exit 0, with a body and without.
    [Theory]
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

    // R21: a stale explains: warning never affects readiness, on the not-ready side too. ExplainsTests
    // pins the ready side.
    [Fact]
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

    // R21 with R17: the warnings, and the --base or origin/HEAD they compare with, are the checked
    // tree's, not the current directory's. The row runs from a clean clone that has neither origin/HEAD
    // nor a seed branch.
    [Theory]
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
