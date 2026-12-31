namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

public sealed class MarkdownCheckTests
{
    private const string Guide = DocsCase.Guide + "\n# Guide\n\n";
    private const string Body = "\n# Doc\n\nText.\n";

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("check dropped code and emphasized words from both local and cross-page anchors")]
    [Trait("Job", "trap: DYD-4997 check dropped code and emphasized words from both local and cross-page anchors")]
    public void HeadingAnchors_KeepAllVisibleWords()
    {
        using var docs = new DocsCase();
        const string headings = "## `dydo wait`\n\n## **Configure**\n\n## [Read **more**](#doc)\n\n## API`v2`\n\n## Order - process\n";
        const string links = "[wait](#dydo-wait) [setup](#configure) [read](#read-more) [api](#apiv2) [order](#order---process)\n";
        var here = docs.Write("guides/doc.md", DocsCase.Guide + Body + headings + "\n" + links);
        var there = docs.Write("guides/other.md", DocsCase.Guide + Body + links.Replace("(#", "(./doc.md#"));
        docs.Expect(0, "check");

        File.AppendAllText(here, "[short](#api)\n");
        File.AppendAllText(there, "[short](./doc.md#api)\n");
        var (_, output) = docs.Expect(1, "check");
        Assert.Contains("Broken link: #api", output);
        Assert.Contains("Broken link: ./doc.md#api", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a code example, comment or empty heading supplied a missing title")]
    [Trait("Job", "trap: DYD-4998 a code example, comment or empty heading supplied a missing title")]
    [InlineData("~~~bash\n# Install the tool\nnpm ci\n~~~")]
    [InlineData("<!--\n# Example\n-->")]
    [InlineData("#\n\n## Details")]
    public void ATitleMustBeARealHeading(string example)
    {
        using var docs = new DocsCase();
        var page = docs.Write("guides/page.md", DocsCase.Guide + "\n" + example + "\n");
        Assert.Contains("Missing title", docs.Expect(1, "check", page).Output);
        File.AppendAllText(page, "\n# **Setup**\n");
        docs.Expect(0, "check", page);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("an empty fence prevented checking links after it and anchors on the page")]
    [Trait("Job", "trap: DYD-5149 an empty fence prevented checking links after it and anchors on the page")]
    [InlineData("~~~")]
    [InlineData("```")]
    public void AnEmptyFence_LeavesTheRestOfThePageReadable(string fence)
    {
        using var docs = new DocsCase();
        var page = docs.Write("guides/page.md", Guide + $"{fence}\n{fence}\n");
        var other = docs.Write("guides/other.md", Guide + "[go](./page.md#guide)\n");
        docs.Expect(0, "check", page);
        docs.Expect(0, "check", other);
        docs.Expect(0, "check");

        File.AppendAllText(page, "\n[missing](./absent.md)\n");
        File.AppendAllText(other, "[missing](./page.md#absent)\n");
        var (_, output) = docs.Expect(1, "check");
        Assert.Contains("Broken link: ./absent.md", output);
        Assert.Contains("Broken link: ./page.md#absent", output);
        Assert.DoesNotContain("cannot parse", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("check rejected a relative link to a package README outside the docs tree")]
    [Trait("Job", "trap: DYD-298 check rejected a relative link to a package README outside the docs tree")]
    public void ARepositoryReadme_CanBeLinkedWithItsHeading()
    {
        using var docs = new DocsCase();
        var readme = docs.WriteFile("src/pkg/README.md", "# Package\n\n## API `v2`\n");
        var page = docs.Write("guides/page.md", Guide + "[Overview](../../src/pkg/README.md) [API](../../src/pkg/README.md#api-v2)\n");
        docs.Expect(0, "check");

        File.AppendAllText(page, "[absent](../../src/pkg/README.md#absent)\n");
        Assert.Contains("Broken link: ../../src/pkg/README.md#absent", docs.Expect(1, "check").Output);
        File.Delete(readme);
        Assert.Contains("Found 3 errors", docs.Expect(1, "check").Output);

        docs.Write("agents/private.md", Guide);
        docs.WriteFile("../outside.md", "# Outside\n");
        File.WriteAllText(page, Guide + "[excluded](../agents/private.md) [outside](../../../outside.md)\n");
        Assert.Contains("Found 2 errors", docs.Expect(1, "check").Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("links to a package README cannot follow a symlink outside the project")]
    [Trait("Job", "contract: links to a package README cannot follow a symlink outside the project")]
    [InlineData("")]
    [InlineData("#outside")]
    public void ALinkedPackageOutsideTheProject_IsNotRead(string anchor)
    {
        if (OperatingSystem.IsWindows()) return;
        using var docs = new DocsCase();
        docs.WriteFile("../pkg/README.md", "# Outside\n");
        Directory.CreateSymbolicLink(docs.At("src"), Path.Combine(docs.Scratch, "pkg"));
        docs.Write("guides/page.md", Guide + $"[outside](../../src/README.md{anchor})\n");
        Assert.Contains("Broken link: ../../src/README.md" + anchor, docs.Expect(1, "check").Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("check pointed to dydo/ instead of the configured folder on an off-limits finding")]
    [Trait("Job", "trap: DYD-5109 check pointed to dydo/ instead of the configured folder on an off-limits finding")]
    [InlineData(null, 0)]
    [InlineData("```\nmissing.txt\n```\n", 0)]
    [InlineData("```\n*.tmp\n", 1)]
    public void TheFinding_NamesTheActualOffLimitsPage(string? body, int code)
    {
        using var docs = new DocsCase("""{"version":1,"structure":{"root":"knowledge"},"scanExclude":["_system/.local/","agents/"]}""");
        Directory.Move(docs.Docs, docs.At("knowledge"));
        if (body == null) File.Delete(docs.At("knowledge/files-off-limits.md"));
        else docs.WriteFile("knowledge/files-off-limits.md", "---\ntype: config\n---\n\n# Files Off-Limits\n\n" + body);

        var (_, output) = docs.Expect(code, "check");

        Assert.Contains("knowledge/files-off-limits.md", output);
        Assert.DoesNotContain("dydo/files-off-limits.md", output);
    }
}
