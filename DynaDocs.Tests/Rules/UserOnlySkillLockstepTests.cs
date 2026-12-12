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
    [InlineData(Flag, null, ClaudeOnly)]
    [InlineData(Flag, "policy:\n  allow_implicit_invocation: true\n", ClaudeOnly)]
    [InlineData(Flag, "interface:\n  allow_implicit_invocation: false\n", ClaudeOnly)]
    [InlineData(null, "policy:\n  allow_implicit_invocation: false\n", CodexOnly)]
    [InlineData(Flag, "interface:\n  display_name: \"Retro\"\npolicy:\n  allow_implicit_invocation: false\n", null)]
    [InlineData(null, "policy:\n  allow_implicit_invocation: true\n", null)]
    [InlineData(null, null, null)]
    public void OneSwitchWithoutTheOther_FailsAndNamesTheSkill(string? claudeFlag, string? openAiYaml, string? problem) =>
        AssertMismatches(claudeFlag, openAiYaml, problem);

    [Theory]
    [Trait("Job", "trap: DYD-2507 an exact line match missed a switch that carried a trailing YAML comment, so a mismatch passed in either direction")]
    [InlineData("disable-model-invocation: true # explicit only", null, ClaudeOnly)]
    [InlineData("disable-model-invocation:   True", null, ClaudeOnly)]
    [InlineData(null, "policy:\n  allow_implicit_invocation: false # explicit only\n", CodexOnly)]
    [InlineData(null, "policy: # Codex\n  allow_implicit_invocation:  FALSE\n", CodexOnly)]
    [InlineData("disable-model-invocation: true # explicit only", "policy:  # Codex\n  # a note\n  allow_implicit_invocation: false # explicit only\n", null)]
    public void ACommentOrSpacingNeverHidesASwitch(string? claudeFlag, string? openAiYaml, string? problem) =>
        AssertMismatches(claudeFlag, openAiYaml, problem);

    private const string Flag = "disable-model-invocation: true";
    private const string ClaudeOnly = "SKILL.md sets disable-model-invocation: true, but agents/openai.yaml does not set allow_implicit_invocation: false";
    private const string CodexOnly = "agents/openai.yaml sets allow_implicit_invocation: false, but SKILL.md does not set disable-model-invocation: true";

    private static void AssertMismatches(string? claudeFlag, string? openAiYaml, string? problem)
    {
        var skills = Directory.CreateTempSubdirectory("dydo-user-only-").FullName;
        try
        {
            Write(skills, "productivity/retro/SKILL.md",
                "---\r\nname: retro\r\ndescription: \"x\"\r\n" + (claudeFlag == null ? "" : claudeFlag + "\r\n") + "---\r\n\r\n# Retro\r\n");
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
        return lines.Skip(1).TakeWhile(line => line != "---")
            .Any(line => !Indented(line) && Is(line, "disable-model-invocation", "true"));
    }

    private static bool CodexBlocked(string skill)
    {
        var yaml = Path.Combine(skill, "agents", "openai.yaml");
        if (!File.Exists(yaml))
            return false;
        var inPolicy = false;
        foreach (var line in Lines(yaml).Where(line => line.Length > 0))
        {
            if (!Indented(line))
                inPolicy = Is(line, "policy", "");
            else if (inPolicy && Is(line, "allow_implicit_invocation", "false"))
                return true;
        }
        return false;
    }

    private static bool Indented(string line) => line.Length > 0 && char.IsWhiteSpace(line[0]);

    // A YAML `key: value` line, the value compared as YAML 1.2 reads a boolean: true, True or TRUE.
    private static bool Is(string line, string key, string value)
    {
        var colon = line.IndexOf(':');
        return colon > 0
            && line[..colon].Trim() == key
            && line[(colon + 1)..].Trim() is var found
            && (found == value || found == Capitalized(value) || found == value.ToUpperInvariant());
    }

    private static string Capitalized(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];

    // Each line with its trailing whitespace and any YAML comment removed: a # that opens the line's
    // text, or follows a space or tab, starts a comment.
    private static string[] Lines(string path) =>
        File.ReadAllText(path).Replace("\r\n", "\n").Split('\n').Select(line => WithoutComment(line).TrimEnd()).ToArray();

    private static string WithoutComment(string line)
    {
        for (var i = 0; i < line.Length; i++)
            if (line[i] == '#' && (i == 0 || char.IsWhiteSpace(line[i - 1])))
                return line[..i];
        return line;
    }

    private static void Write(string root, string path, string text)
    {
        var full = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }
}
