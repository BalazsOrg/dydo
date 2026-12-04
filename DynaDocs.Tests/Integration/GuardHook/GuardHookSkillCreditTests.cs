namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge at the hook (DYD-1852, DYD-1871): a Write or Edit that adds a credit comment
/// to a file under skills/ meets a warn naming third-party-notices/; the same write retried passes.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookSkillCreditTests : GuardHookCaseBase
{
    private const string Credit = "<!-- Adapted from someone/skills grill at 0123456789abcdef0123456789abcdef01234567 (MIT). -->";

    private const string SkillPath = "skills/productivity/grill/SKILL.md";

    private string Write(string path, string content, string? agentId = null) =>
        Hook("Write", new Dictionary<string, string> { ["file_path"] = Path.Combine(TestDir, path), ["content"] = content }, agentId);

    private string Edit(string path, string oldText, string newText) =>
        Hook("Edit", new Dictionary<string, string>
        {
            ["file_path"] = Path.Combine(TestDir, path), ["old_string"] = oldText, ["new_string"] = newText,
        });

    [Theory]
    [Trait("Job", "contract: DYD-1852 a write that puts a credit comment into a skill is warned once, naming third-party-notices/, in both lanes; the same write retried passes")]
    [InlineData(null)]
    [InlineData("worker-1")]
    public async Task WritingASkillCredit_IsWarnedOnce_ThenPasses(string? agentId)
    {
        await InitProjectAsync("none");
        var write = Write(SkillPath, $"# Grill\n\n{Credit}\n\nAsk one question at a time.\n", agentId);

        var first = await GuardWithStdinAsync(write);
        var retry = Decision(await GuardWithStdinAsync(write));

        var stderr = first.AssertPreToolUseDenied();
        Assert.Contains("third-party-notices/", stderr);
        Assert.Contains(SkillPath + ": " + Credit, stderr);
        Assert.Equal("allow", retry);
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 the hook warns on each credit-comment shape: a licence in parentheses, an opening Credit:, an attribution verb before from; wrapped or not")]
    [InlineData("<!-- Synthetic upstream (Zlib). -->")]
    [InlineData("<!-- Adapted, with changes, from Synthetic Manual. -->")]
    [InlineData("<!-- Adapted / with changes / from Synthetic Manual. -->")]
    [InlineData("<!-- Synthetic upstream (BSD-3-Clause). -->")]
    [InlineData("<!-- Synthetic upstream (GPL-3.0-or-later). -->")]
    [InlineData("<!-- Adapted from [Synthetic upstream](https://example.test/skill). -->")]
    [InlineData("<!-- Credit: Synthetic upstream -->")]
    [InlineData("<!--\n  Adapted from someone/skills grill\n  at 0123456 (MIT).\n-->")]
    public async Task WritingEachCreditShape_IsWarned(string credit)
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Write(SkillPath, $"# Grill\n\n{credit}\n"));

        Assert.Contains("third-party-notices/", result.AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 a skill with no credit comment, or a credit outside skills/, is written without a warn")]
    [InlineData(SkillPath, "# Grill\n\n<!-- see \"Fog of war\": kept for later -->\n\nAsk one question at a time.\n")]
    [InlineData(SkillPath, "# Grill\n\n<!-- Updated timeout from 5 to 10 seconds. -->\n")]
    [InlineData(SkillPath, "# Grill\n\n<!-- Updated the defaults from config/defaults.json to config/override.json. -->\n")]
    [InlineData(SkillPath, "# Grill\n\nCredit: Synthetic upstream, in prose outside a comment.\n")]
    [InlineData(SkillPath, "# Grill\n\n<!-- Spec note (BSD-3-Clause-synthetic). -->\n")]
    [InlineData(SkillPath, "# Grill\n\n<!-- See the note (GPL-synthetic). -->\n")]
    [InlineData(SkillPath, "# Grill\n\n<!-- Keep the original wording (Note). -->\n")]
    [InlineData("docs/notes.md", "# Notes\n\n" + Credit + "\n")]
    [InlineData("third-party-notices/someone.md", "# Someone\n\n" + Credit + "\n")]
    public async Task WritingWithoutASkillCredit_Passes(string path, string content)
    {
        await InitProjectAsync("none");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Write(path, content))));
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 an Edit is judged on the file it leaves: a new credit warns; prose, or an edit that keeps an existing credit, passes")]
    [InlineData("Ask one question.", "Ask one question.\n\n" + Credit, false)]
    [InlineData(Credit + "\nAsk one question.", Credit + "\nAsk two questions.", true)]
    [InlineData("token balance", "credits: remaining balance", true)]
    public async Task EditingASkill_IsJudgedOnTheFileItLeaves(string oldText, string newText, bool passes)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, $"# Grill\n\nShow the player {oldText}\n");

        var decision = Decision(await GuardWithStdinAsync(Edit(SkillPath, oldText, newText)));

        Assert.Equal(passes ? "allow" : "deny", decision);
    }

    [Theory]
    [Trait("Job", "trap: DYD-1872/DYD-1875 a Write that kept an existing credit warned: the file read as empty past 1 MiB, or the credit reformatted")]
    [InlineData(10, Credit)]
    [InlineData(1_200_000, Credit)]
    [InlineData(10, "<!--Adapted from someone/skills grill at 0123456789abcdef0123456789abcdef01234567 (MIT).-->")]
    public async Task RewritingASkillThatKeepsItsCredit_Passes(int bodyLength, string kept)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, $"# Grill\n\n{Credit}\n\n{new string('x', bodyLength)}\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Write(SkillPath, $"# Grill\n\n{kept}\n\nAsk one question.\n"))));
    }

    [Theory]
    [Trait("Job", "trap: DYD-1875 reformatting the delimiters of a credit the file already holds read as a new credit")]
    [InlineData("<!-- Credit: Synthetic upstream -->", "<!--Credit: Synthetic upstream-->")]
    [InlineData("<!-- Credit: Synthetic upstream -->", "<!--\n  Credit:   Synthetic upstream\n-->")]
    public async Task ReformattingAnExistingCredit_Passes(string before, string after)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, $"# Grill\n\n{before}\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Edit(SkillPath, before, after))));
    }

    [Theory]
    [Trait("Job", "trap: DYD-1880 an Edit without replace_all was previewed as replacing every occurrence, though the host refuses an ambiguous one")]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AnAmbiguousEdit_IsJudgedAsTheHostApplies(bool replaceAll, bool warns)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, "# Grill\n\nPlaceholder one.\n\nPlaceholder two.\n");
        var input = new Dictionary<string, object>
        {
            ["file_path"] = Path.Combine(TestDir, SkillPath), ["old_string"] = "Placeholder",
            ["new_string"] = "<!-- Credit: Synthetic upstream -->", ["replace_all"] = replaceAll,
        };

        var decision = Decision(await GuardWithStdinAsync(Hook("Edit", input)));

        Assert.Equal(warns ? "deny" : "allow", decision);
    }

    [Fact]
    [Trait("Job", "contract: DYD-1871 the nudge does not judge a Codex apply_patch: the hook allows it")]
    public async Task ACodexPatch_IsLeftToTheRepositoryTest()
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(ApplyPatch(TestDir, null, "*** Add File: " + SkillPath, "+# Grill", "+" + Credit));

        Assert.Equal("allow", Decision(result));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1878 a backslash in a POSIX file name was read as a separator, so the guard judged another file")]
    public async Task ABackslashInAPosixFileName_IsTakenLiterally()
    {
        Skip.If(OperatingSystem.IsWindows(), "a backslash is a separator on Windows");
        await InitProjectAsync("none");
        WriteFile("skills/synthetic/note\\draft.md", $"# Draft\n\n{Credit}\n");

        var result = await GuardWithStdinAsync(Write("skills/synthetic/note\\draft.md", $"# Draft, edited\n\n{Credit}\n"));

        Assert.Equal("allow", Decision(result));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1872 a skill directory linked outside the project was read, and the answer showed what the outside file held")]
    public async Task SkillDirectoryLinkedOutside_IsNeitherReadNorJudged()
    {
        await InitProjectAsync("none");
        var outside = Path.Combine(HostScratch, "outside-skill");
        Directory.CreateDirectory(outside);
        Directory.CreateDirectory(Path.Combine(TestDir, "skills"));
        try { Directory.CreateSymbolicLink(Path.Combine(TestDir, "skills", "linked"), outside); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }
        var write = Write("skills/linked/SKILL.md", $"# Linked\n\n{Credit}\n");

        File.WriteAllText(Path.Combine(outside, "SKILL.md"), Credit + "\n");
        var held = Decision(await GuardWithStdinAsync(write));
        File.WriteAllText(Path.Combine(outside, "SKILL.md"), "# Clean\n");
        var clean = Decision(await GuardWithStdinAsync(write));

        Assert.Equal(("allow", "allow"), (held, clean));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-1852 a write through a skill projection (.claude/skills/<name>) reaches the canonical skill and is judged")]
    public async Task WritingThroughASkillProjection_IsWarned()
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, "# Grill\n");
        Directory.CreateDirectory(Path.Combine(TestDir, ".claude", "skills"));
        try { Directory.CreateSymbolicLink(Path.Combine(TestDir, ".claude", "skills", "grill"), Path.Combine(TestDir, "skills", "productivity", "grill")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }

        var result = await GuardWithStdinAsync(Write(".claude/skills/grill/SKILL.md", $"# Grill\n\n{Credit}\n"));

        Assert.Contains(SkillPath + ": " + Credit, result.AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 the credit shape the nudge and the tree test share, read through SkillCreditComments.Find")]
    [InlineData(Credit, true)]
    [InlineData("<!-- Adopted unchanged from mattpocock/skills grilling at bbadaa6 (MIT). -->", true)]
    [InlineData("<!-- Proof adapted from t3dotgg/tstack full-send at 1085050 (MIT). -->", true)]
    [InlineData("<!-- Borrowed from https://example.com/skill -->", true)]
    [InlineData("<!-- Statechart companion (Apache-2.0) -->", true)]
    [InlineData("<!-- Vendored — lightly — from someone/thing -->", true)]
    [InlineData("<!-- Updated timeout from 5 to 10 seconds. -->", false)]
    [InlineData("<!-- see \"Fog of war\": in-scope fog -->", false)]
    [InlineData("<!-- Written by hand. Every line is checked against statechart/captain/. -->", false)]
    [InlineData("<!-- Ported the three examples over from the old page. -->", false)]
    [InlineData("credits: remaining balance (MIT)", false)]
    public void SkillCreditComments_FindsCreditComments(string text, bool credit)
    {
        Assert.Equal(credit, SkillCreditComments.Find($"# Skill\n\n{text}\n").Count == 1);
    }
}
