namespace DynaDocs.Tests.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// dydo's product law lives in its `dydo-principles` skill and its axioms file (DR 073). A project
/// gets it as one reference doc, `Scaffold/dydo/reference/dydo-principles.md`, which `dydo init`
/// writes and `update-dydo` merges. These tests keep that copy equal to a deterministic render of
/// the skill and the axioms, and keep every DR's `applies:` slug resolving to the law.
/// </summary>
[Trait("Job", "DYD-1867: the downstream copy of dydo's law matches the skill, and every applies: slug resolves")]
public partial class DydoPrinciplesReferenceTests
{
    private const string SkillFolder = "skills/engineering/dydo-principles";
    private const string AxiomsFile = "dydo/law/dydo/axioms.md";
    private const string ReferenceFile = "Scaffold/dydo/reference/dydo-principles.md";
    private const string DecisionsFolder = "dydo/project/decisions";
    private const string RetiredFile = "dydo/law/dydo/retired.md";

    // Set to rewrite the reference copy from the skill instead of asserting it.
    private const string RenderVariable = "DYDO_RENDER_PRINCIPLES_REFERENCE";

    private const string Header = """
        ---
        area: reference
        type: reference
        ---

        # dydo Principles

        dydo's own product law, for reference: the axioms it builds on and the principles that follow
        from them. dydo keeps this law in its `dydo-principles` skill, and `dydo init` and `update-dydo`
        write this copy from it. Leave this file as dydo wrote it; your project's own principles live
        in its principles skills, which `author-principles` writes.

        """;

    private const string Footer = """
        ## Related

        - [dydo Glossary](./dydo-glossary.md) - Axiom, Principle and Case law
        """;

    [Fact]
    public void ReferenceCopy_IsTheRenderOfTheSkillAndTheAxioms()
    {
        var root = RepositoryRoot();
        var expected = Render(root);
        var path = Path.Combine(root, ReferenceFile);

        if (Environment.GetEnvironmentVariable(RenderVariable) == "1")
            File.WriteAllText(path, expected);

        var actual = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";
        Assert.True(expected == actual,
            $"{ReferenceFile} differs from the render of {SkillFolder} and {AxiomsFile}. "
            + $"Rerun this test with {RenderVariable}=1 to rewrite it, then review the diff.");
    }

    [Fact]
    public void EveryIndexLine_HasItsLeaf_AndEveryLeaf_ItsIndexLine()
    {
        var root = RepositoryRoot();
        var indexed = IndexLines(root).Select(line => line.Slug).ToList();
        var leaves = Directory.GetFiles(Path.Combine(root, SkillFolder, "resources"), "*.md")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .OrderBy(slug => slug, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(indexed.Count, indexed.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(leaves, indexed.OrderBy(slug => slug, StringComparer.Ordinal).ToList());
    }

    // A leaf may cite a broader principle; the axioms list their principles instead (DYD-2039).
    [Fact]
    public void EveryCitedSlug_IsAPrinciple()
    {
        var root = RepositoryRoot();
        var principles = IndexLines(root).Select(line => line.Slug).ToHashSet(StringComparer.Ordinal);

        foreach (var (slug, cite) in Cites(root))
        {
            Assert.True(principles.Contains(cite.Groups["slug"].Value),
                $"{slug} cites {cite.Groups["slug"].Value}, which is no principle");
            Assert.True(File.Exists(Path.Combine(root, cite.Groups["path"].Value)),
                $"{slug} cites {cite.Groups["slug"].Value} at {cite.Groups["path"].Value}, which does not exist");
        }
    }

    [Fact]
    public void NoLeaf_NamesOrLinksAnAxiom()
    {
        var root = RepositoryRoot();
        var axioms = AxiomLists(root).Keys.ToList();
        var named = new List<string>();

        foreach (var (slug, _) in IndexLines(root))
        {
            var leaf = string.Join('\n', Leaf(root, slug));
            named.AddRange(axioms.Where(axiom => leaf.Contains(axiom, StringComparison.Ordinal)).Select(axiom => $"{slug}: {axiom}"));
            if (leaf.Contains(AxiomsFile, StringComparison.Ordinal) || leaf.Contains("axioms.md", StringComparison.Ordinal))
                named.Add($"{slug}: {AxiomsFile}");
        }

        Assert.True(axioms.Count > 0, $"{AxiomsFile} has no axioms");
        Assert.True(named.Count == 0, "leaves that name or link an axiom:\n  " + string.Join("\n  ", named));
    }

    [Fact]
    public void EveryAxiomListEntry_IsAPrincipleWithItsLeaf()
    {
        var root = RepositoryRoot();
        var principles = IndexLines(root).Select(line => line.Slug).ToHashSet(StringComparer.Ordinal);

        foreach (var (axiom, listed) in AxiomLists(root))
        {
            Assert.Equal(listed.Count, listed.Distinct(StringComparer.Ordinal).Count());
            foreach (var slug in listed)
                Assert.True(principles.Contains(slug), $"{axiom} lists {slug}, which is no principle in the index");
        }
    }

    // The chain: each principle is listed under an axiom, or cites a broader principle that leads to one.
    [Fact]
    public void EveryPrinciple_IsReachedFromAnAxiom()
    {
        var root = RepositoryRoot();
        var reached = AxiomLists(root).Values.SelectMany(listed => listed).ToHashSet(StringComparer.Ordinal);
        var cites = Cites(root).ToList();

        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var (slug, cite) in cites)
            {
                if (reached.Contains(cite.Groups["slug"].Value) && reached.Add(slug))
                    grew = true;
            }
        }

        var unreached = IndexLines(root).Select(line => line.Slug).Where(slug => !reached.Contains(slug)).ToList();
        Assert.True(unreached.Count == 0, "principles no axiom's list reaches:\n  " + string.Join("\n  ", unreached));
    }

    [Fact]
    public void EveryDecisionRecordAppliesSlug_ResolvesToTheLaw()
    {
        var root = RepositoryRoot();
        var known = LawSlugs(root);
        var unresolved = new List<string>();

        foreach (var record in Directory.GetFiles(Path.Combine(root, DecisionsFolder), "*.md"))
        {
            var applies = File.ReadLines(record).FirstOrDefault(line => line.StartsWith("applies: [", StringComparison.Ordinal));
            if (applies is null)
                continue;

            var slugs = applies["applies: [".Length..].TrimEnd(']').Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            unresolved.AddRange(slugs
                .Where(slug => slug != "new-ground" && slug.StartsWith("dydo-", StringComparison.Ordinal) && !known.Contains(slug))
                .Select(slug => $"{Path.GetFileName(record)}: {slug}"));
        }

        Assert.True(unresolved.Count == 0, "applies: slugs with no axiom or principle:\n  " + string.Join("\n  ", unresolved));
    }

    [Fact]
    public void ARetiredPrinciple_StillResolves_ThroughTheRetiredList()
    {
        var root = Path.Combine(Path.GetTempPath(), $"dydo-retired-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "dydo/law/dydo"));
            File.WriteAllText(Path.Combine(root, RetiredFile),
                "| Slug | Statement | Retired or superseded by <slug> | Reason |\n"
                + "| --- | --- | --- | --- |\n"
                + "| `dydo-effort-old-rule` | An old rule. | superseded by dydo-effort-right-agent | Merged. |\n");

            Assert.Equal(["dydo-effort-old-rule"], RetiredSlugs(root).ToList());
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    // The render: the header, the axioms one level down, each group's leaves under it in index
    // order, each leaf under its slug with its title line dropped, and the footer. The axioms'
    // lists and the leaves' cites are reduced to slugs: the paths name files a project does not have.
    internal static string Render(string root)
    {
        var text = new StringBuilder(Header.ReplaceLineEndings("\n"));

        text.Append("\n## Axioms\n");
        foreach (var line in AxiomSections(root))
        {
            text.Append('\n').Append(line.StartsWith("## ", StringComparison.Ordinal)
                ? "#" + line
                : CitePathRegex().Replace(line, ""));
        }

        text.Append("\n\n## Principles\n");
        foreach (var line in SkillBody(root))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                text.Append("\n#").Append(line).Append('\n');
                continue;
            }

            var index = IndexLineRegex().Match(line);
            if (!index.Success)
                continue;

            var slug = index.Groups["slug"].Value;
            text.Append("\n#### ").Append(slug).Append("\n\n");
            foreach (var leafLine in Leaf(root, slug).Skip(1).SkipWhile(string.IsNullOrWhiteSpace))
            {
                text.Append(leafLine.StartsWith("cites: ", StringComparison.Ordinal)
                    ? CitePathRegex().Replace(leafLine, "")
                    : leafLine).Append('\n');
            }
        }

        text.Append('\n').Append(Footer.ReplaceLineEndings("\n")).Append('\n');
        return text.ToString();
    }

    // The axioms file between its first `## ` heading and its Related section, trailing blanks trimmed.
    private static List<string> AxiomSections(string root)
    {
        var lines = ReadLines(Path.Combine(root, AxiomsFile))
            .SkipWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
            .TakeWhile(line => line != "## Related")
            .ToList();

        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1]))
            lines.RemoveAt(lines.Count - 1);

        return lines;
    }

    // Each axiom's slug, with the principles its list names, in order. Each entry's path must be
    // its principle's leaf.
    private static Dictionary<string, List<string>> AxiomLists(string root)
    {
        var lists = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        List<string>? current = null;

        foreach (var line in AxiomSections(root))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                current = [];
                lists.Add(line[3..].Trim(), current);
                continue;
            }

            var entry = AxiomListEntryRegex().Match(line);
            if (!entry.Success || current is null)
                continue;

            var slug = entry.Groups["slug"].Value;
            Assert.Equal($"{SkillFolder}/resources/{slug}.md", entry.Groups["path"].Value);
            current.Add(slug);
        }

        return lists;
    }

    // Every leaf's cites, as (citing slug, cited match); a leaf without a cites line cites nothing.
    private static IEnumerable<(string Slug, Match Cite)> Cites(string root) =>
        IndexLines(root).SelectMany(line => Leaf(root, line.Slug)
            .Where(leafLine => leafLine.StartsWith("cites: ", StringComparison.Ordinal))
            .SelectMany(cites => CiteRegex().Matches(cites))
            .Select(cite => (line.Slug, cite)));

    private static IEnumerable<string> SkillBody(string root) =>
        ReadLines(Path.Combine(root, SkillFolder, "SKILL.md")).Skip(1).SkipWhile(line => line != "---").Skip(1);

    private static List<(string Slug, string Line)> IndexLines(string root) =>
        SkillBody(root)
            .Select(line => (Match: IndexLineRegex().Match(line), Line: line))
            .Where(pair => pair.Match.Success)
            .Select(pair => (pair.Match.Groups["slug"].Value, pair.Line))
            .ToList();

    private static List<string> Leaf(string root, string slug)
    {
        var lines = ReadLines(Path.Combine(root, SkillFolder, "resources", slug + ".md"));
        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1]))
            lines.RemoveAt(lines.Count - 1);

        return lines;
    }

    private static HashSet<string> LawSlugs(string root)
    {
        var axioms = AxiomSections(root)
            .Where(line => line.StartsWith("## ", StringComparison.Ordinal))
            .Select(line => line[3..].Trim());

        return axioms
            .Concat(IndexLines(root).Select(line => line.Slug))
            .Concat(RetiredSlugs(root))
            .ToHashSet(StringComparer.Ordinal);
    }

    // A retired or superseded principle leaves the skill for the retired list, and a DR that applied
    // it still resolves there (DR 066: slugs are never renamed or reused).
    internal static IEnumerable<string> RetiredSlugs(string root) =>
        ReadLines(Path.Combine(root, RetiredFile))
            .Select(line => RetiredRowRegex().Match(line))
            .Where(row => row.Success)
            .Select(row => row.Groups["slug"].Value);

    private static List<string> ReadLines(string path) =>
        File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n').ToList();

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DynaDocs.sln")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not find repository root.");
    }

    [GeneratedRegex(@"^- \[(?<slug>[a-z0-9-]+)\]\(resources/\k<slug>\.md\) - ")]
    private static partial Regex IndexLineRegex();

    [GeneratedRegex(@"`(?<slug>[a-z0-9-]+)` \(`(?<path>[^`]+)`\)")]
    private static partial Regex CiteRegex();

    [GeneratedRegex(@"^\|\s*`?(?<slug>dydo-[a-z0-9-]+)`?\s*\|")]
    private static partial Regex RetiredRowRegex();

    [GeneratedRegex(@" \(`[^`]+`\)")]
    private static partial Regex CitePathRegex();

    [GeneratedRegex(@"^- `(?<slug>[a-z0-9-]+)` \(`(?<path>[^`]+)`\)$")]
    private static partial Regex AxiomListEntryRegex();
}
