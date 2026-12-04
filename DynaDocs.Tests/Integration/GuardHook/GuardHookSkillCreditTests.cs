namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Commands;

/// <summary>
/// The skill-credit nudge at the hook (DYD-1852): a write that puts a credit line into a file under
/// skills/ meets a warn naming third-party-notices/; the same write retried passes.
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
    [Trait("Job", "contract: DYD-1852 a write that puts a credit line into a skill is warned once, naming third-party-notices/, in both lanes; the same write retried passes")]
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
    [Trait("Job", "contract: DYD-1852 a skill without a credit line, or a credit outside skills/, is written without a warn")]
    [InlineData(SkillPath, "# Grill\n\n<!-- see \"Fog of war\": kept for later -->\n\nAsk one question at a time.\n")]
    [InlineData("docs/notes.md", "# Notes\n\n" + Credit + "\n")]
    [InlineData("third-party-notices/someone.md", "# Someone\n\n" + Credit + "\n")]
    public async Task WritingWithoutASkillCredit_Passes(string path, string content)
    {
        await InitProjectAsync("none");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Write(path, content))));
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 an Edit is judged on what it adds: a new credit warns; an edit that keeps an existing credit passes")]
    [InlineData("Ask one question.", "Ask one question.\n\n" + Credit, false)]
    [InlineData(Credit + "\nAsk one question.", Credit + "\nAsk two questions.", true)]
    public async Task EditingASkill_IsJudgedOnWhatItAdds(string oldText, string newText, bool passes)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, $"# Grill\n\n{oldText}\n");

        var decision = Decision(await GuardWithStdinAsync(Edit(SkillPath, oldText, newText)));

        Assert.Equal(passes ? "allow" : "deny", decision);
    }

    [Fact]
    [Trait("Job", "contract: DYD-1852 a Write is judged against the file it replaces: rewriting a skill that already carries a credit passes")]
    public async Task RewritingASkillThatKeepsItsCredit_Passes()
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, $"# Grill\n\n{Credit}\n");

        Assert.Equal("allow", Decision(await GuardWithStdinAsync(Write(SkillPath, $"# Grill\n\n{Credit}\n\nAsk one question.\n"))));
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 a Codex apply_patch is judged on each file's added lines against its removed ones")]
    [InlineData(false, "*** Add File: skills/productivity/grill/SKILL.md", "+# Grill", "+" + Credit)]
    [InlineData(false, "*** Update File: skills/productivity/grill/SKILL.md", "@@", "-# Grill", "+# Grill", "+" + Credit)]
    [InlineData(true, "*** Update File: skills/productivity/grill/SKILL.md", "@@", "-" + Credit, "+" + Credit, "+Ask one question.")]
    [InlineData(true, "*** Add File: docs/notes.md", "+" + Credit)]
    public async Task PatchingASkill_IsJudgedOnItsAddedLines(bool passes, params string[] body)
    {
        await InitProjectAsync("none");
        WriteFile(SkillPath, $"# Grill\n\n{Credit}\n");

        var decision = Decision(await GuardWithStdinAsync(ApplyPatch(TestDir, null, body)));

        Assert.Equal(passes ? "allow" : "deny", decision);
    }

    [Theory]
    [Trait("Job", "contract: DYD-1852 what counts as a credit line: an HTML comment naming where a passage came from or its license, a Credit comment, a credits: key")]
    [InlineData(Credit, true)]
    [InlineData("<!-- Adopted unchanged from mattpocock/skills grilling at bbadaa6 (MIT). -->", true)]
    [InlineData("<!-- Proof adapted from t3dotgg/tstack full-send at 1085050 (MIT). -->", true)]
    [InlineData("<!-- Statechart companion (Apache-2.0) -->", true)]
    [InlineData("<!-- Credit: Dex Horthy -->", true)]
    [InlineData("  credits:", true)]
    [InlineData("<!-- see \"Fog of war\": in-scope fog -->", false)]
    [InlineData("<!-- Written by hand. Every line is checked against statechart/captain/. -->", false)]
    [InlineData("Real content only, copied from the source.", false)]
    public void IsSkillCredit_ReadsALine(string line, bool credit)
    {
        Assert.Equal(credit, GuardCommand.IsSkillCredit(line));
    }
}
