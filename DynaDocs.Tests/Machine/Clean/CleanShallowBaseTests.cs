namespace DynaDocs.Tests.Machine.Clean;

using DynaDocs.Utils;
using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanShallowBaseTests : IDisposable
{
    private const string Kept = "kept (not merged into origin/master)";
    private const string Lacking = "kept (not merged into origin/master; the squash check failed: this shallow clone lacks history it needs, which git fetch --unshallow origin brings)";
    private const string Changed = "kept (not merged into origin/master; the squash check failed: a fetch changed where this shallow clone's history ends while it ran)";

    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a merge base that is older than the real one, since a shallow clone hides that, makes a branch that takes a change back look merged")]
    [InlineData("nowhere", Kept)]
    [InlineData("at the first commit", Kept)]
    [InlineData("on origin's way to the real base", Lacking)]
    [Trait("Job", "trap: DYD-4670, a merge base that is older than the real one, since a shallow clone hides that, makes a branch that takes a change back look merged")]
    public void ARevertInAShallowClone_IsNotTakenForMerged(string cut, string outcome)
    {
        var (tree, first, hiding) = Revert();
        if (cut != "nowhere")
            File.WriteAllText(Shallow, (cut == "at the first commit" ? first : hiding) + "\n");

        AssertOutcome(tree, outcome);
    }

    [SkippableTheory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a fetch that deepened a shallow clone between two git calls paired the merge base of the old history with the end of the new one, and an unmerged branch went")]
    [InlineData("deepened after the base was found", "hiding", "merge-base --all", "", "first")]
    [InlineData("deepened after the walk", "hiding", "rev-list", "", "first")]
    [InlineData("completed after the base was found", "hiding", "merge-base --all", "", "nothing")]
    [InlineData("cut while the base was looked for, and deepened again", "first", "merge-base --all", "hiding", "first")]
    [Trait("Job", "trap: DYD-4712, a fetch that deepened a shallow clone between two git calls paired the merge base of the old history with the end of the new one, and an unmerged branch went")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AHistoryThatChangesDuringTheCheck_IsNotTrusted(string change, string start, string call, string before, string after)
    {
        Skip.If(OperatingSystem.IsWindows(), "The git that changes the clone is a Unix shell script.");
        var (tree, first, hiding) = Revert();
        string Write(string cut) => cut switch
        {
            "" => ":",
            "nothing" => $"rm '{Shallow}'",
            _ => $"echo {(cut == "first" ? first : hiding)} > '{Shallow}'",
        };
        File.WriteAllText(Shallow, (start == "first" ? first : hiding) + "\n");
        var git = InstalledProgram.Require("git");
        var bin = Directory.CreateDirectory(Path.Combine(_case.Root, "bin")).FullName;
        var once = Path.Combine(_case.Root, "changed");
        File.WriteAllText(Path.Combine(bin, "git"), $$"""
            #!/bin/sh
            case " $* " in
              *" {{call}} "*) [ -e '{{once}}' ] || hit=1 ;;
            esac
            [ -z "$hit" ] || { : > '{{once}}'; {{Write(before)}}; }
            '{{git}}' "$@"
            code=$?
            [ -z "$hit" ] || { {{Write(after)}}; }
            exit $code

            """.ReplaceLineEndings("\n"));
        File.SetUnixFileMode(Path.Combine(bin, "git"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        _case.Machine.Set("PATH", bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));

        AssertOutcome(tree, Changed);

        Assert.True(File.Exists(once), $"{change}: the clone never changed");
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("the first of several merge bases can be the one from which an unmerged branch looks merged")]
    [InlineData("2026-01-01T00:00:00Z", "2026-01-02T00:00:00Z")]
    [InlineData("2026-01-02T00:00:00Z", "2026-01-01T00:00:00Z")]
    [Trait("Job", "trap: DYD-4712, the first of several merge bases can be the one from which an unmerged branch looks merged")]
    public void OneOfTwoMergeBases_IsNotTrusted(string changed, string other)
    {
        var main = _case.Main;
        var first = _case.Tip("master");
        Git(main, "branch", "side");
        _case.Machine.Set("GIT_COMMITTER_DATE", changed);
        CommitFile(main, "readme.md", "changed\n");
        var one = _case.Tip("master");
        _case.Machine.Set("GIT_COMMITTER_DATE", other);
        Git(main, "switch", "-q", "side");
        CommitFile(main, "side.txt", "side\n");
        _case.Machine.Set("GIT_COMMITTER_DATE", null);
        Git(main, "switch", "-q", "master");
        Git(main, "merge", "-q", "--no-ff", "--no-edit", "side");
        var tree = Path.Combine(_case.Root, "on-feature");
        Git(main, "worktree", "add", "-q", "-b", "feature", tree, "side");
        Git(tree, "merge", "-q", "--no-ff", "--no-edit", one);
        CommitFile(tree, "readme.md", "hello\n");
        Git(main, "push", "-q", "origin", "master");
        File.WriteAllText(Shallow, first + "\n");
        Assert.Equal(2, Git(main, "merge-base", "--all", "master", "feature").Text.Trim().Split('\n').Length);

        AssertOutcome(tree, Lacking);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a git replace --graft or an info/grafts file that leads past the real merge base made an unmerged branch look merged")]
    [InlineData("replace")]
    [InlineData("graft")]
    [Trait("Job", "trap: DYD-4712 and DYD-4718, a git replace --graft or an info/grafts file that leads past the real merge base made an unmerged branch look merged")]
    public void AReplacedCommit_DoesNotMoveTheBase(string means)
    {
        var (tree, first, hiding) = Revert();
        File.WriteAllText(Shallow, first + "\n");
        CleanReplacedHistoryTests.SetParent(_case.Main, means, hiding, first);
        Assert.Equal(first, Git(_case.Main, "merge-base", "master", "feature").Text.Trim());

        AssertOutcome(tree, Kept);
    }

    private string Shallow => Path.Combine(_case.Main, ".git", "shallow");

    private (string Tree, string First, string Hiding) Revert()
    {
        var main = _case.Main;
        var first = _case.Tip("master");
        Git(main, "branch", "old");
        CommitFile(main, "readme.md", "changed\n");
        var tree = _case.AddWorktree("feature");
        Git(tree, "revert", "--no-edit", "HEAD");
        CommitFile(main, "end.txt", "where the history ends\n");
        var hiding = _case.Tip("master");
        Git(main, "switch", "-q", "old");
        CommitFile(main, "side.txt", "side\n");
        Git(main, "switch", "-q", "master");
        Git(main, "merge", "-q", "--no-ff", "--no-edit", "old");
        Git(main, "push", "-q", "origin", "master");
        return (tree, first, hiding);
    }

    private void AssertOutcome(string tree, string outcome)
    {
        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout + stderr);
        Assert.Contains($"; branch feature {outcome}", LineFor(stdout, tree));
        Assert.True(_case.HasBranch("feature"));
    }
}
