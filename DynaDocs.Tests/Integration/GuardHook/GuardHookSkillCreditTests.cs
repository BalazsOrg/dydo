namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge at the hook (DYD-1852): a write that adds a credit comment to a file under
/// skills/ meets a warn naming third-party-notices/; the same write retried passes.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookSkillCreditTests : GuardHookCaseBase
{
    private const string Credit = "<!-- Adapted from someone/skills grill at 0123456789abcdef0123456789abcdef01234567 (MIT). -->";

    private const string OtherCredit = "<!-- Adapted from other/skills grill at 0123456789abcdef0123456789abcdef01234567 (MIT). -->";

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
    [Trait("Job", "contract: DYD-1852 a skill with no credit comment, or a credit outside skills/, is written without a warn")]
    [InlineData(SkillPath, "# Grill\n\n<!-- see \"Fog of war\": kept for later -->\n\nAsk one question at a time.\n")]
    [InlineData(SkillPath, "# Grill\n\n<!-- Updated timeout from 5 to 10 seconds. -->\n")]
    [InlineData("docs/notes.md", "# Notes\n\n" + Credit + "\n")]
    [InlineData("third-party-notices/someone.md", "# Someone\n\n" + Credit + "\n")]
    public async Task WritingWithoutASkillCredit_Passes(string path, string content)
    {
        await InitProjectAsync("none");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Write(path, content))));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1872 a credit wrapped across lines inside one HTML comment was missed")]
    public async Task WritingAWrappedCreditComment_IsWarned()
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Write(SkillPath, "# Grill\n\n<!--\n  Adapted from someone/skills grill\n  at 0123456 (MIT).\n-->\n"));

        Assert.Contains("third-party-notices/", result.AssertPreToolUseDenied());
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
    [Trait("Job", "trap: DYD-1872 a Write that kept an existing credit warned, the file read as empty past 1 MiB")]
    [InlineData(10)]
    [InlineData(1_200_000)]
    public async Task RewritingASkillThatKeepsItsCredit_Passes(int bodyLength)
    {
        await InitProjectAsync("none");
        var body = new string('x', bodyLength);
        WriteFile(SkillPath, $"# Grill\n\n{Credit}\n\n{body}\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Write(SkillPath, $"# Grill\n\n{Credit}\n\nAsk one question.\n"))));
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 a Codex apply_patch is judged per file: an Add File against the file it overwrites, an Update File's added lines against its removed ones")]
    [InlineData(false, "*** Add File: skills/productivity/fresh/SKILL.md", "+# Fresh", "+" + Credit)]
    [InlineData(true, "*** Add File: skills/productivity/grill/SKILL.md", "+# Grill, renamed", "+" + Credit)]
    [InlineData(false, "*** Update File: skills/productivity/grill/SKILL.md", "@@", "-# Grill", "+# Grill", "+" + OtherCredit)]
    [InlineData(true, "*** Update File: skills/productivity/grill/SKILL.md", "@@", "-" + Credit, "+" + Credit, "+Ask one question.")]
    [InlineData(true, "*** Add File: docs/notes.md", "+" + Credit)]
    public async Task PatchingASkill_IsJudgedPerFile(bool passes, params string[] body)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, $"# Grill\n\n{Credit}\n");

        var decision = Decision(await GuardWithStdinAsync(ApplyPatch(TestDir, null, body)));

        Assert.Equal(passes ? "allow" : "deny", decision);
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
    [Trait("Job", "trap: DYD-1875 a patch's added lines joined across hunks invented a credit, or missed one inserted between unchanged delimiters")]
    [InlineData(true, "@@", " # Grill", "-<!-- Note one.", "+<!-- Adapted heading", "@@", " Ask one question.", "-Plain end. -->", "+from config/defaults. -->")]
    [InlineData(false, "@@", " <!--", "+Credit: Synthetic upstream", " -->")]
    public async Task PatchingASkill_IsJudgedOnTheFileItLeaves(bool passes, params string[] hunks)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, "# Grill\n<!-- Note one.\nstill one -->\n<!--\n-->\nAsk one question.\nPlain end. -->\n");

        var decision = Decision(await GuardWithStdinAsync(ApplyPatch(TestDir, null, ["*** Update File: " + SkillPath, .. hunks])));

        Assert.Equal(passes ? "allow" : "deny", decision);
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

    [Fact]
    [Trait("Job", "contract: DYD-1852 a patch that moves a file carrying a credit into skills/ is warned")]
    public async Task MovingACreditIntoSkills_IsWarned()
    {
        await InitProjectAsync("none");
        WriteFile("docs/borrowed.md", $"# Borrowed\n\n{Credit}\n");

        var result = await GuardWithStdinAsync(ApplyPatch(TestDir, null,
            "*** Update File: docs/borrowed.md", "*** Move to: " + SkillPath, "@@", "-# Borrowed", "+# Grill"));

        Assert.Contains(SkillPath + ": " + Credit, result.AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 a credit comment names a license in parentheses, opens with Credit:, or says a passage was adapted, adopted, ported, vendored or borrowed from somewhere")]
    [InlineData(Credit, true)]
    [InlineData("<!-- Adopted unchanged from mattpocock/skills grilling at bbadaa6 (MIT). -->", true)]
    [InlineData("<!-- Proof adapted from t3dotgg/tstack full-send at 1085050 (MIT). -->", true)]
    [InlineData("<!-- Adapted from [Synthetic upstream](https://example.test/skill). -->", true)]
    [InlineData("<!-- Borrowed from https://example.com/skill -->", true)]
    [InlineData("<!-- Statechart companion (Apache-2.0) -->", true)]
    [InlineData("<!-- Credit: Dex Horthy -->", true)]
    [InlineData("<!--\n  Vendored\n  from someone/thing\n-->", true)]
    [InlineData("<!-- Updated timeout from 5 to 10 seconds. -->", false)]
    [InlineData("<!-- Updated the defaults from config/defaults.json to config/override.json. -->", false)]
    [InlineData("<!-- see \"Fog of war\": in-scope fog -->", false)]
    [InlineData("<!-- Written by hand. Every line is checked against statechart/captain/. -->", false)]
    [InlineData("credits: remaining balance (MIT)", false)]
    public void SkillCreditComments_FindsCreditComments(string text, bool credit)
    {
        Assert.Equal(credit, SkillCreditComments.Find($"# Skill\n\n{text}\n").Count == 1);
    }
}
