namespace DynaDocs.Tests.Integration.Setup;

using System.Text;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class InitKeepsFilesTests : SetupCaseBase
{
    private const string OwnText = "# Our instructions\n\nNever deploy on Fridays.\n";

    private async Task<CommandResult> RunInitAsync(string integration, string how, Action arrange)
    {
        if (how == "join")
        {
            await InitAsync("none");
            File.Delete(PathOf("AGENTS.md"));
        }
        arrange();
        return how == "join" ? await DydoAsync("init", integration, "--join") : await DydoAsync("init", integration);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("where AGENTS.md is a link that leads to CLAUDE.md, init claude compared the file with itself and deleted it, the only real file; the link may be relative, absolute, through a linked folder, or in another letter case")]
    [InlineData("CLAUDE.md", "init")]
    [InlineData("CLAUDE.md", "join")]
    [InlineData("<project>/CLAUDE.md", "init")]
    [InlineData("here/CLAUDE.md", "init")]
    [InlineData("claude.md", "init")]
    [Trait("Job", "trap: DYD-4341: where AGENTS.md is a link that leads to CLAUDE.md, init claude compared the file with itself and deleted it, the only real file; the link may be relative, absolute, through a linked folder, or in another letter case")]
    public async Task AClaudeMdThatAgentsMdLinksTo_IsKept(string target, string how)
    {
        var result = await RunInitAsync("claude", how, () =>
        {
            WriteText("CLAUDE.md", OwnText);
            if (target.StartsWith("here", StringComparison.Ordinal))
                Directory.CreateSymbolicLink(PathOf("here"), TestDir);
            File.CreateSymbolicLink(PathOf("AGENTS.md"),
                target.Replace("<project>", TestDir).Replace('/', Path.DirectorySeparatorChar));
        });

        result.AssertSuccess();
        Assert.True(File.Exists(PathOf("CLAUDE.md")), $"CLAUDE.md, the only real file, is gone:\n{result.Stdout}");
        Assert.Equal(OwnText, ReadFile("CLAUDE.md"));
        if (target != "claude.md" || File.Exists(PathOf("claude.md")))
            Assert.Equal(OwnText, ReadFile("AGENTS.md"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("a CLAUDE.md that is itself a link to AGENTS.md still goes, and the text stays in AGENTS.md")]
    [Trait("Job", "trap: DYD-4341's twin: a CLAUDE.md that is itself a link to AGENTS.md still goes, and the text stays in AGENTS.md")]
    public async Task AClaudeMdThatLinksToAgentsMd_IsRemoved()
    {
        WriteText("AGENTS.md", OwnText);
        File.CreateSymbolicLink(PathOf("CLAUDE.md"), "AGENTS.md");

        await InitAsync("claude");

        AssertFileNotExists("CLAUDE.md");
        Assert.Equal(OwnText, ReadFile("AGENTS.md"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("a CLAUDE.md that links to nothing stopped init half-way, after dydo.json was written")]
    [Trait("Job", "trap: DYD-4341: a CLAUDE.md that links to nothing stopped init half-way, after dydo.json was written")]
    public async Task AClaudeMdThatLinksToNothing_DoesNotStopInit()
    {
        File.CreateSymbolicLink(PathOf("CLAUDE.md"), "missing.md");

        await InitAsync("claude");

        AssertFileExists(".claude/settings.json");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("bytes that are not UTF-8 all read as the same character, so init took a CLAUDE.md for a copy of a different AGENTS.md and deleted it")]
    [Trait("Job", "trap: DYD-4341: bytes that are not UTF-8 all read as the same character, so init took a CLAUDE.md for a copy of a different AGENTS.md and deleted it")]
    public async Task AClaudeMdThatDiffersOnlyInBytesThatAreNotUtf8_IsKept()
    {
        var own = Encoding.Latin1.GetBytes("# Caf\u00e9\n");
        WriteBytes("CLAUDE.md", own);
        WriteBytes("AGENTS.md", Encoding.Latin1.GetBytes("# Caf\u00e8\n"));

        await InitAsync("claude");

        Assert.Equal(own, Bytes("CLAUDE.md"));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("init took a host settings file it could not read (a comment, a trailing comma, a list, bytes that are not UTF-8) for a missing one and wrote its own over it; it stops before it writes anything and names the file")]
    [InlineData("claude", ".claude/settings.local.json", "{ \"permissions\": { \"deny\": [ \"Read(./secrets/**)\" ], } }", "init")]
    [InlineData("claude", ".claude/settings.local.json", "{ \"permissions\": { \"deny\": [ \"Read(./secrets/**)\" ], } }", "join")]
    [InlineData("claude", ".claude/settings.local.json", "[ \"Read(./secrets/**)\" ]", "init")]
    [InlineData("claude", ".claude/settings.local.json", "{ \"env\": { \"NAME\": \"Caf\u00e9\" } }", "init")]
    [InlineData("claude", ".claude/settings.json", "{ \"env\": { \"NAME\": \"Caf\u00e9\" } }", "init")]
    [InlineData("codex", ".codex/hooks.json", "{\n  // our audit\n  \"hooks\": {}\n}", "init")]
    [InlineData("codex", ".codex/hooks.json", "{\n  // our audit\n  \"hooks\": {}\n}", "join")]
    [Trait("Job", "trap: DYD-4346: init took a host settings file it could not read (a comment, a trailing comma, a list, bytes that are not UTF-8) for a missing one and wrote its own over it; it stops before it writes anything and names the file")]
    public async Task AHostSettingsFileInitCannotRead_StopsItBeforeAnyWrite(string integration, string file, string content, string how)
    {
        Dictionary<string, byte[]> before = [];

        var result = await RunInitAsync(integration, how, () =>
        {
            WriteBytes(file, Encoding.Latin1.GetBytes(content));
            before = Snapshot();
        });

        AssertUnchanged(before, result);
        Assert.True(result.ExitCode != 0, $"exit 0, expected a refusal:\n{result.Stdout}");
        Assert.Contains(file, result.Stderr);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("an entry in a comment suppressed a real one and appending mixed line endings")]
    [Trait("Job", "trap: DYD-4757: comments and longer paths suppressed real ignore entries and appending mixed LF into CRLF")]
    public async Task Gitignore_MatchesWholeLinesAndKeepsCrlf()
    {
        const string own = "\uFEFF/.agents/skills/\r\n# dydo/agents/\r\n.claude/settings.local.json.bak";
        WriteText(".gitignore", own);

        await InitAsync("claude");
        var installed = Bytes(".gitignore");
        await InitAsync("claude", "--join");

        Assert.Equal(installed, Bytes(".gitignore"));
        var content = ReadFile(".gitignore");
        Assert.Equal(content.ReplaceLineEndings("\r\n"), content);
        var lines = content.Split("\r\n");
        foreach (var row in new[] { "dydo/agents/", ".claude/settings.local.json", "/.agents/skills/" })
            Assert.Single(lines, line => line == row);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("adding dydo's lines to a .gitignore that is not UTF-8 replaced the user's bytes")]
    [Trait("Job", "trap: DYD-4341: adding dydo's lines to a .gitignore that is not UTF-8 replaced the user's bytes")]
    public async Task AGitignoreThatIsNotUtf8_KeepsItsBytes()
    {
        var own = Encoding.Latin1.GetBytes("# Caf\u00e9\nbuild/\n");
        WriteBytes(".gitignore", own);

        await InitAsync("none");

        Assert.Equal(own, Bytes(".gitignore")[..own.Length]);
        Assert.Contains("dydo/agents/", ReadFile(".gitignore").Split('\n'));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("init and --join rewrote .codex/rules/dydo.rules over the user's own rules; each different text is kept in a copy the command names")]
    [Trait("Job", "trap: DYD-4341: init and --join rewrote .codex/rules/dydo.rules over the user's own rules; each different text is kept in a copy the command names")]
    public async Task CodexRulesTheUserEdited_AreCopiedBeforeTheRewrite()
    {
        const string Rules = ".codex/rules/dydo.rules";
        await InitAsync("codex");
        var written = ReadFile(Rules);

        WriteText(Rules, "# first edit\n");
        var result = await InitAsync("codex", "--join");
        WriteText(Rules, "# second edit\n");
        await InitAsync("codex", "--join");

        Assert.Equal("# first edit\n", ReadFile(Rules + ".bak"));
        Assert.Equal("# second edit\n", ReadFile(Rules + ".bak2"));
        Assert.Contains(Rules + ".bak", result.Stdout + result.Stderr);
        Assert.Equal(written, ReadFile(Rules));
    }
}
