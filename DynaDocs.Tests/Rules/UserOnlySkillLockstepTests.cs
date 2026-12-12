namespace DynaDocs.Tests.Rules;

/// <summary>
/// A skill only the user may start needs two switches: <c>disable-model-invocation: true</c> in its
/// SKILL.md header for Claude, and <c>allow_implicit_invocation: false</c> under <c>policy:</c> in its
/// agents/openai.yaml for Codex. Retro once carried the first alone, and only a review caught it
/// (DYD-1547 r1 B1). This test fails CI on any canonical skill that sets one switch without the other.
/// </summary>
public sealed class UserOnlySkillLockstepTests
{
    [Fact]
    [Trait("Job", "contract: DYD-2460 every canonical skill that Claude may not start on its own is closed to Codex too, and the other way round")]
    public void EveryUserOnlySkill_BlocksClaudeAndCodexAlike()
    {
        var skills = Path.Combine(Path.GetDirectoryName(RepositoryFiles.Locate("setup-skills.mjs"))!, "skills");

        Assert.Contains(CanonicalSkills(skills), skill => ClaudeBlocked(skill));
        var mismatches = Mismatches(skills);

        Assert.True(mismatches.Count == 0,
            "A user-only skill needs both switches: disable-model-invocation: true in its SKILL.md header, and "
            + "policy: allow_implicit_invocation: false in its agents/openai.yaml. Set both, or neither:\n"
            + string.Join("\n", mismatches));
    }

    [Theory]
    [Trait("Job", "trap: DYD-1547 r1 B1 retro set disable-model-invocation: true without agents/openai.yaml, and no check compared the two")]
    [InlineData(true, null, "SKILL.md sets disable-model-invocation: true, but agents/openai.yaml does not set allow_implicit_invocation: false")]
    [InlineData(true, "policy:\n  allow_implicit_invocation: true\n", "SKILL.md sets disable-model-invocation: true, but agents/openai.yaml does not set allow_implicit_invocation: false")]
    [InlineData(true, "interface:\n  allow_implicit_invocation: false\n", "SKILL.md sets disable-model-invocation: true, but agents/openai.yaml does not set allow_implicit_invocation: false")]
    [InlineData(false, "policy:\n  allow_implicit_invocation: false\n", "agents/openai.yaml sets allow_implicit_invocation: false, but SKILL.md does not set disable-model-invocation: true")]
    [InlineData(true, "interface:\n  display_name: \"Retro\"\npolicy:\n  allow_implicit_invocation: false\n", null)]
    [InlineData(false, "policy:\n  allow_implicit_invocation: true\n", null)]
    [InlineData(false, null, null)]
    public void OneSwitchWithoutTheOther_FailsAndNamesTheSkill(bool claudeBlocked, string? openAiYaml, string? problem)
    {
        var skills = Directory.CreateTempSubdirectory("dydo-user-only-").FullName;
        try
        {
            Write(skills, "productivity/retro/SKILL.md",
                "---\r\nname: retro\r\ndescription: \"x\"\r\n" + (claudeBlocked ? "disable-model-invocation: true\r\n" : "") + "---\r\n\r\n# Retro\r\n");
            if (openAiYaml != null) Write(skills, "productivity/retro/agents/openai.yaml", openAiYaml);
            Write(skills, "productivity/papercut/SKILL.md", "---\nname: papercut\n---\n\n# Papercut\n");
            Write(skills, "productivity/papercut/resources/note.md", "---\ndisable-model-invocation: true\n---\n");

            var mismatches = Mismatches(skills);

            Assert.Equal(problem == null ? [] : [$"productivity/retro: {problem}"], mismatches);
        }
        finally
        {
            Directory.Delete(skills, recursive: true);
        }
    }

    [Fact]
    [Trait("Job", "contract: DYD-2460 only the SKILL.md header counts; the flag in a skill's body or a resource's header is no switch")]
    public void TheFlagCountsOnlyInTheSkillHeader()
    {
        var skills = Directory.CreateTempSubdirectory("dydo-user-only-").FullName;
        try
        {
            Write(skills, "engineering/principles/SKILL.md", "---\nname: principles\n---\n\ndisable-model-invocation: true\n");
            Write(skills, "engineering/principles/resources/leaf.md", "---\ndisable-model-invocation: true\n---\n");

            Assert.Empty(Mismatches(skills));
        }
        finally
        {
            Directory.Delete(skills, recursive: true);
        }
    }

    private static List<string> Mismatches(string skills) =>
        CanonicalSkills(skills)
            .Select(skill => (Skill: skill, Claude: ClaudeBlocked(skill), Codex: CodexBlocked(skill)))
            .Where(s => s.Claude != s.Codex)
            .Select(s => Path.GetRelativePath(skills, s.Skill).Replace('\\', '/') + ": " + (s.Claude
                ? "SKILL.md sets disable-model-invocation: true, but agents/openai.yaml does not set allow_implicit_invocation: false"
                : "agents/openai.yaml sets allow_implicit_invocation: false, but SKILL.md does not set disable-model-invocation: true"))
            .Order(StringComparer.Ordinal)
            .ToList();

    // setup-skills.mjs's walk rule: a folder holding SKILL.md is a skill, and its subfolders are never
    // walked; any other folder under skills/ is a category, walked at any depth.
    private static IEnumerable<string> CanonicalSkills(string directory)
    {
        foreach (var child in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
        {
            if (File.Exists(Path.Combine(child, "SKILL.md")))
                yield return child;
            else
                foreach (var skill in CanonicalSkills(child))
                    yield return skill;
        }
    }

    private static bool ClaudeBlocked(string skill)
    {
        var lines = Lines(Path.Combine(skill, "SKILL.md"));
        if (lines.Length == 0 || lines[0] != "---")
            return false;
        return lines.Skip(1).TakeWhile(line => line != "---").Any(line => line == "disable-model-invocation: true");
    }

    private static bool CodexBlocked(string skill)
    {
        var yaml = Path.Combine(skill, "agents", "openai.yaml");
        if (!File.Exists(yaml))
            return false;
        var inPolicy = false;
        foreach (var line in Lines(yaml))
        {
            if (line.Length > 0 && !char.IsWhiteSpace(line[0]))
                inPolicy = line.TrimEnd() == "policy:";
            else if (inPolicy && line.Trim() == "allow_implicit_invocation: false")
                return true;
        }
        return false;
    }

    private static string[] Lines(string path) =>
        File.ReadAllText(path).Replace("\r\n", "\n").Split('\n').Select(line => line.TrimEnd()).ToArray();

    private static void Write(string root, string path, string text)
    {
        var full = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }
}
