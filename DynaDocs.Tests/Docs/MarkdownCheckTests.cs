namespace DynaDocs.Tests.Docs;

public sealed class MarkdownCheckTests
{
    private const string Guide = DocsCase.Guide + "\n# Guide\n\n";
    private const string Body = "\n# Doc\n\nText.\n";

    [Fact]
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

    [Fact]
    [Trait("Job", "trap: DYD-4410 check ignored full, collapsed, shortcut and image references")]
    public void Check_FollowsEachUsedReferenceAtItsOwnLine()
    {
        using var docs = new DocsCase();
        docs.Write("guides/source.md", DocsCase.Guide + Body + "[text][one]\n[two][]\n[three]\n![pic][four]\n\n"
            + "[one]: ./one.md\n[two]: ./two.md\n[three]: ./three.md\n[four]: ./four.png\n[unused]: ./unused.md\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("Line 9: Broken link: ./one.md", output);
        Assert.Contains("Line 10: Broken link: ./two.md", output);
        Assert.Contains("Line 11: Broken link: ./three.md", output);
        Assert.Contains("Line 12: Broken link: ./four.png", output);
        Assert.DoesNotContain("unused.md", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-5503 single-token footnotes became links to the text of the note")]
    public void Footnotes_AreNotReferencesToFiles()
    {
        using var docs = new DocsCase();
        var page = docs.Write("guides/page.md", Guide + "One.[^1] Two.[^2] Three.[^3] Four.[^4] Five.[^5]\n\n"
            + "[^1]: Services/Foo.cs:33\n[^2]: [Spec](https://example.com/spec)\n[^3]: Ibid.\n"
            + "[^4]: `Foo.Bar`\n[^5]: A longer note.\n");
        docs.Expect(0, "check");

        File.AppendAllText(page, "\n[read][ref] [^label](./inline.md)\n\n[^6]: Ibid.\n[ref]: ./missing.md\n");
        var (_, output) = docs.Expect(1, "check");
        Assert.Contains("Found 2 errors", output);
        Assert.Contains("Broken link: ./missing.md", output);
        Assert.Contains("Broken link: ./inline.md", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-5503 a shortcut definition for x turned a task checkbox into a broken link")]
    public void TheCheckbox_IsNotAUseOfTheShortcut()
    {
        using var docs = new DocsCase();
        const string definitions = "\n\n[x]: ./missing.md\n[unused]: ./other.md\n";
        const string tasks = "- [x] Done\n  - [X] Also done\n- [ ] Later\n\n`[x]`\n\n~~~\n[x]\n~~~\n";
        var page = docs.Write("guides/page.md", Guide + tasks + definitions);
        docs.Expect(0, "check");

        File.WriteAllText(page, Guide + "- [x] Done [x]\n- [x](./inline.md)" + definitions);
        var (_, output) = docs.Expect(1, "check");
        Assert.Contains("Found 2 errors", output);
        Assert.Contains("Line 8: Broken link: ./missing.md", output);
        Assert.Contains("Line 9: Broken link: ./inline.md", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-5503 the graph counted a footnote and a task checkbox as incoming links")]
    public void TheGraph_CountsTheReferenceButNotTheMarkers()
    {
        using var docs = new DocsCase();
        var target = docs.Write("guides/target.md", Guide);
        docs.Write("guides/source.md", Guide + "Text.[^1]\n\n- [x] Done\n\nRead [x].\n\n"
            + "[^1]: ./target.md\n[x]: ./target.md\n");
        var (_, output) = docs.Expect(0, "graph", target, "--incoming");
        Assert.Contains("guides/source.md:12", output);
        Assert.DoesNotContain("guides/source.md:8", output);
        Assert.DoesNotContain("guides/source.md:10", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-4410 graph omitted incoming links written as references")]
    public void Graph_CountsTheReferenceAtThePointOfUse()
    {
        using var docs = new DocsCase();
        var target = docs.Write("guides/target.md", DocsCase.Guide + Body);
        docs.Write("guides/source.md", DocsCase.Guide + Body + "[read][t]\n\n[t]: ./target.md#doc \"title\"\n");

        docs.Expect(0, "check");
        Assert.Contains("guides/source.md:9", docs.Expect(0, "graph", target, "--incoming").Output);
    }

    [Theory]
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
