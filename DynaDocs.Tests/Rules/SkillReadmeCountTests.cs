namespace DynaDocs.Tests.Rules;

using System.Text.RegularExpressions;

/// <summary>
/// skills/README.md and each kind's README (skills/&lt;kind&gt;/README.md) state by hand how many
/// canonical skills they hold. A close-out report once got the count wrong (DYD-1572's trial retro: it
/// said 41, the tree had 40). This test fails CI on any stated count that differs from the skills on
/// disk, naming the file, the stated count and the real one.
/// </summary>
public sealed partial class SkillReadmeCountTests
{
    [Fact]
    [Trait("Job", "contract: DYD-2462 every skill count skills/README.md and the kind READMEs state matches the canonical skills on disk")]
    public void EveryStatedSkillCount_MatchesTheSkillsOnDisk()
    {
        var skills = Path.Combine(Path.GetDirectoryName(RepositoryFiles.Locate("setup-skills.mjs"))!, "skills");

        Assert.NotEmpty(Kinds(skills));
        var drift = Drift(skills);

        Assert.True(drift.Count == 0,
            "A skill README states a count the tree does not hold. Count the folders holding SKILL.md, "
            + "and correct the README:\n" + string.Join("\n", drift));
    }

    [Theory]
    [Trait("Job", "trap: DYD-1572 a hand-kept skill count drifted from the tree (41 stated, 40 real), and no check compared them")]
    [InlineData("README.md", 3, "The 4 canonical dydo skills, sorted by kind:", "skills/README.md:3: states 4 skills in skills/, the tree holds 5")]
    [InlineData("README.md", 5, "- [`tools/`](tools/README.md) - 3 skills. The craft.", "skills/README.md:5: states 3 skills in skills/tools/, the tree holds 4")]
    [InlineData("README.md", 6, "- [`roles/`](roles/README.md) - 2 skills. The officers.", "skills/README.md:6: states 2 skills in skills/roles/, the tree holds 1")]
    [InlineData("README.md", 8, "4 + 2 = 5, the full set.", "skills/README.md:8: states 2 skills in skills/roles/, the tree holds 1")]
    [InlineData("README.md", 8, "4 + 1 = 6, the full set.", "skills/README.md:8: states 6 skills in skills/, the tree holds 5")]
    [InlineData("README.md", 8, "4 = 5, the full set.", "skills/README.md:8: sums 1 kinds, the README lists 2")]
    [InlineData("README.md", 9, "A project copies 5 of them.", "skills/README.md:9: states 5 skills a project copies, the tree holds 4")]
    [InlineData("tools/README.md", 3, "3 skills for tools.", "skills/tools/README.md:3: states 3 skills in skills/tools/, the tree holds 4")]
    [InlineData("tools/README.md", 3, "Tools for everything.", "skills/tools/README.md: states no skill count; say how many skills skills/tools/ holds")]
    public void AWrongCount_FailsAndNamesTheFileTheStatedAndTheRealCount(string file, int line, string planted, string problem)
    {
        var skills = Directory.CreateTempSubdirectory("dydo-skill-counts-").FullName;
        try
        {
            Plant(skills);
            var path = Path.Combine(skills, file);
            var lines = File.ReadAllLines(path);
            lines[line - 1] = planted;
            File.WriteAllLines(path, lines);

            Assert.Equal([problem], Drift(skills));
        }
        finally
        {
            Directory.Delete(skills, recursive: true);
        }
    }

    [Fact]
    [Trait("Job", "contract: DYD-2462 a skill is a folder holding SKILL.md, counted at any depth of its kind and never inside another skill; true counts pass")]
    public void TrueCounts_PassWithNestedCategoriesAndSkillResources()
    {
        var skills = Directory.CreateTempSubdirectory("dydo-skill-counts-").FullName;
        try
        {
            Plant(skills);

            Assert.Empty(Drift(skills));
        }
        finally
        {
            Directory.Delete(skills, recursive: true);
        }
    }

    // Two kinds, listed out of alphabetical order as the real README lists them: tools/ holds four
    // skills, one of them dydo-principles and one carrying a SKILL.md inside its own resources, which
    // is no skill; roles/ holds one, a category down. Five in all; a project copies four.
    private static void Plant(string skills)
    {
        Write(skills, "roles/officers/captain/SKILL.md", "# Captain\n");
        Write(skills, "tools/dydo-principles/SKILL.md", "# Principles\n");
        Write(skills, "tools/grill/SKILL.md", "# Grill\n");
        Write(skills, "tools/grill/resources/SKILL.md", "# Not a skill\n");
        Write(skills, "tools/pr/SKILL.md", "# PR\n");
        Write(skills, "tools/wizard/SKILL.md", "# Wizard\n");
        Write(skills, "README.md", string.Join("\n",
            "# Skills",
            "",
            "The 5 canonical dydo skills, sorted by kind:",
            "",
            "- [`tools/`](tools/README.md) - 4 skills. The craft.",
            "- [`roles/`](roles/README.md) - 1 skills. The officers.",
            "",
            "4 + 1 = 5, the full set.",
            "A project copies 4 of them: `dydo-principles` is dydo's own.",
            ""));
        Write(skills, "roles/README.md", "# Roles\n\n1 skills that carry an identity.\n");
        Write(skills, "tools/README.md", "# Tools\n\n4 skills for tools.\n\nLater prose, such as 9 skills of another project, is not the count.\n");
    }

    private static List<string> Drift(string skills)
    {
        var total = CanonicalSkills(skills).Count();
        var copied = total - CanonicalSkills(skills).Count(skill => Path.GetFileName(skill) == "dydo-principles");
        var held = Kinds(skills).ToDictionary(kind => kind, kind => CanonicalSkills(Path.Combine(skills, kind)).Count());
        var root = Lines(Path.Combine(skills, "README.md"));
        var listed = root.Select(line => KindBullet().Match(line)).Where(m => m.Success).Select(m => m.Groups["kind"].Value).ToList();
        var drift = new List<string>();

        foreach (var (line, number) in root.Select((line, i) => (line, i + 1)))
        {
            if (KindBullet().Match(line) is { Success: true } bullet)
            {
                var kind = bullet.Groups["kind"].Value;
                Compare(drift, "skills/README.md", number, Stated(bullet), $"in skills/{kind}/", held.GetValueOrDefault(kind));
            }
            else if (SkillCount().Match(line) is { Success: true } count)
                Compare(drift, "skills/README.md", number, Stated(count), "in skills/", total);

            if (Sum().Match(line) is { Success: true } sum)
            {
                var terms = sum.Groups["terms"].Value.Split('+').Select(term => int.Parse(term.Trim())).ToList();
                if (terms.Count != listed.Count)
                    drift.Add($"skills/README.md:{number}: sums {terms.Count} kinds, the README lists {listed.Count}");
                else
                    for (var i = 0; i < terms.Count; i++)
                        Compare(drift, "skills/README.md", number, terms[i], $"in skills/{listed[i]}/", held.GetValueOrDefault(listed[i]));
                Compare(drift, "skills/README.md", number, int.Parse(sum.Groups["total"].Value), "in skills/", total);
            }

            if (Copies().Match(line) is { Success: true } copies)
                Compare(drift, "skills/README.md", number, Stated(copies), "a project copies", copied);
        }

        foreach (var (kind, count) in held)
        {
            var lead = Lines(Path.Combine(skills, kind, "README.md"))
                .Select((line, i) => (Match: LeadCount().Match(line), Number: i + 1))
                .FirstOrDefault(found => found.Match.Success);
            if (lead.Match == null)
                drift.Add($"skills/{kind}/README.md: states no skill count; say how many skills skills/{kind}/ holds");
            else
                Compare(drift, $"skills/{kind}/README.md", lead.Number, Stated(lead.Match), $"in skills/{kind}/", count);
        }

        return drift;
    }

    private static void Compare(List<string> drift, string file, int line, int stated, string scope, int real)
    {
        if (stated != real)
            drift.Add($"{file}:{line}: states {stated} skills {scope}, the tree holds {real}");
    }

    private static int Stated(Match match) => int.Parse(match.Groups["count"].Value);

    // A kind is a folder directly under skills/ with a README.md of its own.
    private static List<string> Kinds(string skills) =>
        Directory.GetDirectories(skills)
            .Where(kind => File.Exists(Path.Combine(kind, "README.md")))
            .Select(kind => Path.GetFileName(kind))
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

    private static string[] Lines(string path) => File.ReadAllText(path).Replace("\r\n", "\n").Split('\n');

    private static void Write(string root, string path, string text)
    {
        var full = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    // A kind's bullet in skills/README.md: - [`roles/`](roles/README.md) - 3 skills.
    [GeneratedRegex(@"^- \[`(?<kind>[^/`]+)/`\]\([^)]*\) - (?<count>\d+) skills?\b")]
    private static partial Regex KindBullet();

    // Any other count in skills/README.md is of the whole set: The 45 canonical dydo skills.
    [GeneratedRegex(@"\b(?<count>\d+) (?:canonical )?(?:dydo )?skills?\b")]
    private static partial Regex SkillCount();

    // The sum line: 3 + 18 + 24 = 45, its terms in the order the bullets list the kinds.
    [GeneratedRegex(@"^(?<terms>\d+(?: \+ \d+)+|\d+) = (?<total>\d+)\b")]
    private static partial Regex Sum();

    // The projects' share: A project copies 44 of them, all but dydo-principles.
    [GeneratedRegex(@"\bcopies (?<count>\d+) of them\b")]
    private static partial Regex Copies();

    // A kind README's count opens a line: 18 skills for the craft.
    [GeneratedRegex(@"^(?<count>\d+) skills?\b")]
    private static partial Regex LeadCount();
}
