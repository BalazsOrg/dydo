namespace DynaDocs.Tests.Rules;

using DynaDocs.Commands;

/// <summary>
/// No skill in this repository carries a credit line (DYD-1852): an agent reads every line of a skill
/// it loads, so credits live in third-party-notices/. The guard warns when an agent writes one; this
/// test catches one any other way, a shell command included, before it lands.
/// </summary>
public sealed class SkillTreeCreditTests
{
    // Text a skill ships; installed dependencies and binaries are not skill text.
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".yaml", ".yml", ".txt", ".html", ".mjs", ".js", ".cjs", ".ts", ".json", ".sh", ".ps1", ".py", ".java",
    };

    [Fact]
    [Trait("Job", "contract: DYD-1852 no file under skills/ carries a credit line; every credit lives in third-party-notices/")]
    public void NoSkillFileCarriesACreditLine()
    {
        var root = Path.GetDirectoryName(RepositoryFiles.Locate("setup-skills.mjs"))!;
        var skills = Path.Combine(root, "skills");
        var files = Directory.EnumerateFiles(skills, "*", SearchOption.AllDirectories)
            .Where(f => TextExtensions.Contains(Path.GetExtension(f)))
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Contains("node_modules"))
            .ToList();

        var credits = files
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .Where(l => GuardCommand.IsSkillCredit(l.Text))
            .Select(l => $"{Path.GetRelativePath(root, l.File)}:{l.Line}: {l.Text.Trim()}")
            .ToList();

        Assert.NotEmpty(files);
        Assert.True(credits.Count == 0,
            "Move each credit to its upstream's file under third-party-notices/ and delete it from the skill:\n" + string.Join("\n", credits));
    }
}
