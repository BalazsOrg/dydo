namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge at the hook (DYD-1852): a git commit that adds a credit line to a file
/// under skills/ meets a warn naming third-party-notices/; the same commit retried passes.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookSkillCreditTests : GuardHookCaseBase
{
    private const string Credit = "<!-- Adapted from someone/skills grill at 0123456789abcdef0123456789abcdef01234567 (MIT). -->";

    private async Task InitRepositoryAsync()
    {
        await InitProjectAsync("none");
        Git("init", "-q");
    }

    private void Git(params string[] arguments)
    {
        var result = GitRunner.Run(TestDir, ["-c", "user.name=t", "-c", "user.email=t@t", "-c", "commit.gpgsign=false", .. arguments]);
        Assert.True(result.Ok, $"git {string.Join(' ', arguments)}: {result.Error}");
    }

    private void Stage(string path, string text)
    {
        WriteFile(path, text);
        Git("add", path);
    }

    [Fact]
    [Trait("Job", "contract: DYD-1852 a commit that adds a credit line to a skill file is warned once, naming third-party-notices/; the same commit retried passes")]
    public async Task CommitAddingASkillCredit_IsWarnedOnce_ThenPasses()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n\nAsk one question at a time.\n");

        var first = await GuardWithStdinAsync(Bash("git commit -m 'add grill'"));
        var retry = Decision(await GuardWithStdinAsync(Bash("git commit -m 'add grill'")));

        var stderr = first.AssertPreToolUseDenied();
        Assert.Contains("third-party-notices/", stderr);
        Assert.Contains("skills/productivity/grill/SKILL.md: " + Credit, stderr);
        Assert.Equal("allow", retry);
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 a commit with no credit line in a skill file, or a credit outside skills/, passes")]
    [InlineData("skills/productivity/grill/SKILL.md", "# Grill\n\n<!-- see \"Fog of war\": kept for later -->\n\nAsk one question at a time.\n")]
    [InlineData("docs/notes.md", "# Notes\n\n" + Credit + "\n")]
    public async Task CommitWithoutASkillCredit_Passes(string path, string text)
    {
        await InitRepositoryAsync();
        Stage(path, text);

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Bash("git commit -m 'add file'"))));
    }

    [Fact]
    [Trait("Job", "contract: DYD-1852 git commit -a reads the working tree against HEAD, in the tree git -C names")]
    public async Task CommitAll_ReadsTheWorkingTree_InTheTreeGitCNames()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Git("commit", "-q", "-m", "base");
        WriteFile("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        var staged = Decision(await GuardWithStdinAsync(Bash("git commit -m 'index only'")));
        var all = await GuardWithStdinAsync(Bash($"git -C '{TestDir}' commit -am 'all'"));

        Assert.Equal("allow", staged);
        Assert.Contains("third-party-notices/", all.AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 the commit reader: git -C names the tree; -a, --all and pathspecs take the working tree; option values are not pathspecs")]
    [InlineData("git commit -m 'a b'", null, false)]
    [InlineData("git commit -F msg.txt --author 'A <a@a>'", null, false)]
    [InlineData("git commit -am 'a b'", null, true)]
    [InlineData("git commit --all -m x", null, true)]
    [InlineData("git commit -m x -- skills/a.md", null, true)]
    [InlineData("git commit -m x skills/a.md", null, true)]
    [InlineData("git -C repo commit -m x", "repo", false)]
    [InlineData("git status && git commit -m x", null, false)]
    public void FindCommits_ReadsTreeAndWorkingTree(string command, string? directory, bool workingTree)
    {
        Assert.Equal([new GitCommitCall(directory, workingTree)], PrCallScanner.FindCommits(command, ShellDialect.Posix));
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 text a command only reads, and other git verbs, make no commit")]
    [InlineData("echo 'git commit -m x'")]
    [InlineData("git log --grep commit")]
    [InlineData("rg -n 'git commit' docs")]
    public void FindCommits_IgnoresNonCommits(string command)
    {
        Assert.Empty(PrCallScanner.FindCommits(command, ShellDialect.Posix));
    }
}
