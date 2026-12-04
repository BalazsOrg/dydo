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
    [Trait("Job", "trap: DYD-1854 the hook read the index before a git add on the same line staged the credit")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddThenCommitOnOneLine_IsWarned(bool tracked)
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Git("commit", "-q", "-m", "base");
        var path = tracked ? "skills/productivity/grill/SKILL.md" : "skills/productivity/new/SKILL.md";
        WriteFile(path, $"# Grill\n\n{Credit}\n");

        var result = await GuardWithStdinAsync(Bash($"git add {path} && git commit -m chained"));

        Assert.Contains(path + ": " + Credit, result.AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-1854 a path-limited commit was warned about a credit staged outside its paths")]
    public async Task PathLimitedCommit_IgnoresACreditOutsideItsPaths()
    {
        await InitRepositoryAsync();
        Stage("ordinary.txt", "one\n");
        Git("commit", "-q", "-m", "base");
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");
        WriteFile("ordinary.txt", "two\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Bash("git commit -m selected -- ordinary.txt"))));
        Assert.Contains("third-party-notices/",
            (await GuardWithStdinAsync(Bash("git commit -m selected -- skills/productivity/grill/SKILL.md"))).AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "trap: DYD-1857 diff.mnemonicPrefix or diff.noprefix changed the diff headers and hid a staged credit")]
    [InlineData("diff.mnemonicPrefix")]
    [InlineData("diff.noprefix")]
    public async Task DiffPrefixConfiguration_DoesNotHideACredit(string setting)
    {
        await InitRepositoryAsync();
        Git("config", setting, "true");
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        Assert.Contains("third-party-notices/", (await GuardWithStdinAsync(Bash("git commit -m x"))).AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-1859 a second commit on the line shared the first's key and was dropped, missing the credit staged before it")]
    public async Task SecondCommitOnTheLine_IsReadToo()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Git("commit", "-q", "-m", "base");
        WriteFile("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        var result = await GuardWithStdinAsync(Bash("git commit -m docs && git add skills/productivity/grill/SKILL.md && git commit -m docs"));

        Assert.Contains("third-party-notices/", result.AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-1859 --pathspec-from-file was dropped from an add and from a path-limited commit")]
    public async Task PathspecFromFile_SelectsThePaths()
    {
        await InitRepositoryAsync();
        Stage("ordinary.txt", "one\n");
        Git("commit", "-q", "-m", "base");
        WriteFile("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");
        WriteFile("skill-paths.txt", "skills/productivity/grill/SKILL.md\n");
        WriteFile("ordinary-paths.txt", "ordinary.txt\n");

        var added = await GuardWithStdinAsync(Bash("git add --pathspec-from-file=skill-paths.txt && git commit -m skill"));
        Git("add", "skills/productivity/grill/SKILL.md");
        WriteFile("ordinary.txt", "two\n");
        var limited = Decision(await GuardWithStdinAsync(Bash("git commit -m selected --pathspec-from-file ordinary-paths.txt")));

        Assert.Contains("third-party-notices/", added.AssertPreToolUseDenied());
        Assert.Equal("allow", limited);
    }

    [Fact]
    [Trait("Job", "trap: DYD-1859 a path-limited commit of . was warned about an untracked skill git leaves out")]
    public async Task PathLimitedCommitOfTheTree_IgnoresAnUntrackedSkill()
    {
        await InitRepositoryAsync();
        Stage("ordinary.txt", "one\n");
        Git("commit", "-q", "-m", "base");
        WriteFile("ordinary.txt", "two\n");
        WriteFile("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Bash("git commit -m selected -- ."))));
    }

    [Theory]
    [Trait("Job", "trap: DYD-1859 restaging a clean skill over a staged credit still warned")]
    [InlineData("git commit -am clean")]
    [InlineData("git add skills/productivity/grill/SKILL.md && git commit -m clean")]
    [InlineData("git commit -i -m clean skills/productivity/grill/SKILL.md")]
    public async Task RestagingACleanVersion_Passes(string command)
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Git("commit", "-q", "-m", "base");
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");
        WriteFile("skills/productivity/grill/SKILL.md", "# Grill\n\nAsk one question at a time.\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Bash(command))));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1859 the untracked scan followed a skill symlink and printed its target's lines")]
    public async Task SkillSymlink_IsReadAsItsTargetName()
    {
        await InitRepositoryAsync();
        var outside = Path.Combine(HostScratch, "outside.md");
        File.WriteAllText(outside, Credit + "\n");
        Directory.CreateDirectory(Path.Combine(TestDir, "skills"));
        try { File.CreateSymbolicLink(Path.Combine(TestDir, "skills", "link.md"), outside); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }

        var result = await GuardWithStdinAsync(Bash("git add skills/link.md && git commit -m link"));

        Assert.Equal("allow", Decision(result));
        Assert.DoesNotContain("someone/skills", result.Stderr);
    }

    [Fact]
    [Trait("Job", "trap: DYD-1861 an empty pathspec file made a commit read as path-limited")]
    public async Task PathspecFile_EmptyCommitsTheIndex()
    {
        await InitRepositoryAsync();
        WriteFile("empty.txt", "");
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        var empty = await GuardWithStdinAsync(Bash("git commit -m skill --pathspec-from-file=empty.txt"));

        Assert.Contains("third-party-notices/", empty.AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "trap: DYD-1861/DYD-1863 a C-quoted pathspec line, octal escapes or a character outside the BMP, matched nothing")]
    [InlineData("grill", "\"skills/productivity/gr\\151ll/SKILL.md\"", "add")]
    [InlineData("grill", "\"skills/productivity/gr\\151ll/SKILL.md\"", "commit")]
    [InlineData("💡", "\"skills/productivity/💡\\040x/SKILL.md\"", "commit")]
    public async Task PathspecFile_QuotedLinesAreUnquoted(string name, string entry, string verb)
    {
        await InitRepositoryAsync();
        var folder = name == "grill" ? name : name + " x";
        WriteFile("quoted.txt", entry + "\n");
        Stage($"skills/productivity/{folder}/SKILL.md", "# Skill\n");
        Git("commit", "-q", "-m", "base");
        WriteFile($"skills/productivity/{folder}/SKILL.md", $"# Skill\n\n{Credit}\n");
        var command = verb == "add"
            ? "git add --pathspec-from-file=quoted.txt && git commit -m quoted"
            : "git commit -m quoted --pathspec-from-file=quoted.txt";

        Assert.Contains("third-party-notices/", (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-1863 an index-only first commit hid the credit a later -am on the line commits")]
    public async Task IndexOnlyFirstCommit_DoesNotHideALaterCommitAll()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Stage("ordinary.txt", "one\n");
        Git("commit", "-q", "-m", "base");
        Stage("ordinary.txt", "two\n");
        WriteFile("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");
        var index = File.ReadAllBytes(Path.Combine(TestDir, ".git", "index"));

        Assert.Contains("third-party-notices/",
            (await GuardWithStdinAsync(Bash("git commit -m first && git commit -am second"))).AssertPreToolUseDenied());
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(TestDir, ".git", "index")));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1863 adding a final newline to an existing credit line read as a new credit")]
    public async Task FinalNewlineOnAnExistingCredit_Passes()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}");
        Git("commit", "-q", "-m", "base");
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Bash("git commit -m newline"))));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1863 a :(literal) path was read as a pattern and warned about another skill")]
    public async Task LiteralPathspec_SelectsOnlyItsFile()
    {
        await InitRepositoryAsync();
        Stage("skills/[v1]/SKILL.md", "# One\n");
        Stage("skills/v/SKILL.md", "# Vee\n");
        Git("commit", "-q", "-m", "base");
        WriteFile("skills/[v1]/SKILL.md", "# One\n\nClean.\n");
        Stage("skills/v/SKILL.md", $"# Vee\n\n{Credit}\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Bash("git commit -m selected -- ':(literal)skills/[v1]/SKILL.md'"))));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1863 a -diff attribute turned a staged credit into a binary summary")]
    public async Task DiffAttribute_DoesNotHideACredit()
    {
        await InitRepositoryAsync();
        Stage(".gitattributes", "skills/** -diff\n");
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        Assert.Contains("third-party-notices/", (await GuardWithStdinAsync(Bash("git commit -m x"))).AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-1863 an ignored skill git knows from HEAD, recreated outside the index, slipped a path-limited commit")]
    public async Task IgnoredHeadKnownSkill_IsTakenByItsPath()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Git("commit", "-q", "-m", "base");
        Git("rm", "-q", "--cached", "skills/productivity/grill/SKILL.md");
        WriteFile(".git/info/exclude", "skills/productivity/grill/SKILL.md\n");
        WriteFile("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        Assert.Contains("third-party-notices/",
            (await GuardWithStdinAsync(Bash("git commit -m again -- skills/productivity/grill/SKILL.md"))).AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-1861 a path-limited commit dropped a skill removed from the index and recreated with a credit")]
    public async Task PathLimitedCommit_TakesAPathKnownToHead()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Git("commit", "-q", "-m", "base");
        Git("rm", "-q", "skills/productivity/grill/SKILL.md");
        WriteFile("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");

        var result = await GuardWithStdinAsync(Bash("git commit -m recreate -- skills/productivity/grill/SKILL.md"));

        Assert.Contains("third-party-notices/", result.AssertPreToolUseDenied());
    }

    [Fact]
    [Trait("Job", "trap: DYD-1861 a second commit warned about a credit the first commit on the line had replaced")]
    public async Task LaterCommit_SkipsAPathAnEarlierCommitTook()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Stage("ordinary.txt", "one\n");
        Git("commit", "-q", "-m", "base");
        Stage("skills/productivity/grill/SKILL.md", $"# Grill\n\n{Credit}\n");
        WriteFile("skills/productivity/grill/SKILL.md", "# Grill\n\nAsk one question at a time.\n");
        WriteFile("ordinary.txt", "two\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Bash("git commit -am first && git commit --allow-empty -m second"))));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1861 a skill directory replaced by a symlink let the read follow it and print outside text")]
    public async Task SymlinkedSkillDirectory_IsNotFollowed()
    {
        await InitRepositoryAsync();
        Stage("skills/productivity/grill/SKILL.md", "# Grill\n");
        Git("commit", "-q", "-m", "base");
        var outside = Path.Combine(HostScratch, "outside-skill");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "SKILL.md"), Credit + "\n");
        Directory.Delete(Path.Combine(TestDir, "skills", "productivity", "grill"), recursive: true);
        try { Directory.CreateSymbolicLink(Path.Combine(TestDir, "skills", "productivity", "grill"), outside); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }

        var result = await GuardWithStdinAsync(Bash("git commit -am replace"));

        Assert.Equal("allow", Decision(result));
        Assert.DoesNotContain("someone/skills", result.Stderr);
    }

    [Theory]
    [Trait("Job", "trap: DYD-1861 a working-tree-encoding skill and a skill over 1 MiB hid credits git commits")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WorkingTreeVersion_IsReadAsGitStagesIt(bool utf16)
    {
        await InitRepositoryAsync();
        var path = Path.Combine(TestDir, "skills", "productivity", "grill", "SKILL.md");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.Text.Encoding encoding = utf16 ? new System.Text.UnicodeEncoding(bigEndian: false, byteOrderMark: false) : new System.Text.UTF8Encoding(false);
        var body = utf16 ? "# Grill\n" : "# Grill\n" + new string('x', 1_200_000) + "\n";
        if (utf16)
            Stage(".gitattributes", "skills/** working-tree-encoding=UTF-16LE\n");
        File.WriteAllText(path, body, encoding);
        Git("add", "skills/productivity/grill/SKILL.md");
        Git("commit", "-q", "-m", "base");
        File.WriteAllText(path, body + Credit + "\n", encoding);

        Assert.Contains("third-party-notices/", (await GuardWithStdinAsync(Bash("git commit -am credit"))).AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 the staging reader: git -C names the tree; -a, --all, -i and pathspecs as git reads them; option values are not pathspecs")]
    [InlineData("git commit -m 'a b'", null, "", false, false)]
    [InlineData("git commit -F msg.txt --author 'A <a@a>'", null, "", false, false)]
    [InlineData("git commit -am 'a b'", null, "", true, false)]
    [InlineData("git commit --all -m x", null, "", true, false)]
    [InlineData("git commit -m x -- skills/a.md", null, "skills/a.md", false, false)]
    [InlineData("git commit skills/a.md -m x", null, "skills/a.md", false, false)]
    [InlineData("git commit -i -m x b.md", null, "b.md", false, true)]
    [InlineData("git -C repo commit -m x", "repo", "", false, false)]
    public void FindStagingCalls_ReadsACommit(string command, string? directory, string paths, bool all, bool include)
    {
        var call = Assert.Single(PrCallScanner.FindStagingCalls(command, ShellDialect.Posix));

        Assert.Equal((GitStagingKind.Commit, directory, paths, all, include),
            (call.Kind, call.Directory, string.Join(' ', call.Pathspecs), call.All, call.Include));
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 the staging reader: an add's paths in line order before the commit; -A or -u alone names the whole tree; -u stages tracked files only; a dry run stages nothing")]
    [InlineData("git add a.md b.md && git commit -m x", "Add:a.md b.md:True,Commit::True")]
    [InlineData("git add -A; git commit -m x", "Add::/:True,Commit::True")]
    [InlineData("git stage -u && git commit -m x", "Add::/:False,Commit::True")]
    [InlineData("git add -n a.md && git commit -m x", "Commit::True")]
    [InlineData("git status && git commit -m x", "Commit::True")]
    [InlineData("git commit -m a && git add x.md && git commit -m a", "Commit::True,Add:x.md:True,Commit::True")]
    public void FindStagingCalls_ReadsAddsInOrder(string command, string expected)
    {
        var calls = PrCallScanner.FindStagingCalls(command, ShellDialect.Posix);

        Assert.Equal(expected, string.Join(",", calls.Select(c => $"{c.Kind}:{string.Join(' ', c.Pathspecs)}:{c.Untracked}")));
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 text a command only reads, and other git verbs, stage and commit nothing")]
    [InlineData("echo 'git commit -m x'")]
    [InlineData("git log --grep commit")]
    [InlineData("rg -n 'git commit' docs")]
    public void FindStagingCalls_IgnoresNonStagingCalls(string command)
    {
        Assert.Empty(PrCallScanner.FindStagingCalls(command, ShellDialect.Posix));
    }
}
