namespace DynaDocs.Tests.Commands;

using DynaDocs.Tests.Docs;
using Dytest.TestTags;

[Collection("Integration")]
[Trait("Job", "trap: DYD-1833 a malformed first Related link can abort FutureFeature validation")]
public sealed class CheckMalformedRelatedLinkTests
{
    private const string RelatedRequirement = "FutureFeatures require a ## Related section with a resolving repository link";

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("a malformed first Related link can abort FutureFeature validation")]
    public void Check_ReportsMalformedFirstRelatedLink_AndKeepsCheckingTheFutureFeature()
    {
        const string later = "Line 16: Broken link: ./missing.md";

        var control = CheckIdea("../../index.md");
        Assert.Contains(later, control);
        Assert.DoesNotContain(RelatedRequirement, control);

        var findings = CheckIdea("../../ind\0ex.md");
        Assert.Contains("Line 15: Broken link: ../../ind\0ex.md", findings);
        Assert.Contains(later, findings);
        Assert.Contains(RelatedRequirement, findings);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("a malformed first Related link can abort FutureFeature validation")]
    public void Check_AcceptsResolvingSecondRelatedLink_AfterMalformedFirstLink()
    {
        var findings = CheckIdea("../../ind\0ex.md", secondLink: "[Home](../../index.md)");

        Assert.Contains("Line 15: Broken link: ../../ind\0ex.md", findings);
        Assert.DoesNotContain(findings, row => row.StartsWith("Line 16: Broken link:", StringComparison.Ordinal));
        Assert.DoesNotContain(RelatedRequirement, findings);
    }

    private static string[] CheckIdea(string firstTarget, string secondLink = "[Missing](./missing.md)")
    {
        var root = Directory.CreateTempSubdirectory("dydo-1833-").FullName;
        var docs = Path.Combine(root, "dydo");
        var features = Path.Combine(docs, "project", "future-features");
        Directory.CreateDirectory(features);
        Directory.CreateDirectory(Path.Combine(docs, "_system"));
        File.WriteAllText(Path.Combine(root, "dydo.json"), DocsCase.Config);
        File.WriteAllText(Path.Combine(docs, "index.md"), DocsCase.Hub);
        File.WriteAllText(Path.Combine(docs, "files-off-limits.md"), DocsCase.OffLimits);
        File.WriteAllText(Path.Combine(features, "idea.md"),
            "---\narea: project\ntype: concept\nstatus: idea\n---\n\n# Idea\n\n" +
            "## Rationale\n\nWorth retaining.\n\n## Related\n\n" +
            $"[Index]({firstTarget})\n{secondLink}\n");

        var (code, stdout, stderr) = DydoCli.Run("check", "--root", root);

        Assert.True(code == 1, $"exit {code}, expected 1:\n{stdout}{stderr}");
        Assert.DoesNotContain("Checking dydo.json...", stdout);
        var rows = stdout.ReplaceLineEndings("\n").Split('\n');
        const string document = "  project/future-features/idea.md";
        const string bullet = "    - ";
        Assert.Contains(document, rows);
        return rows.SkipWhile(row => row != document).Skip(1)
            .TakeWhile(row => row.StartsWith(bullet, StringComparison.Ordinal))
            .Select(row => row[bullet.Length..]).ToArray();
    }
}
