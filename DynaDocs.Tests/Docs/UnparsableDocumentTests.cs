namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

[Trait("Job", "trap: DYD-4509 one doc nested too deep to parse stopped every command that scans the docs, and the error named no file")]
public sealed class UnparsableDocumentTests
{
    private const string Guide = DocsCase.Guide;
    private const string Refused = "dydo cannot parse this file";
    private static readonly string Deep = "\n" + new string('>', 1_000) + " x\n";

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("one doc nested too deep to parse stopped every command that scans the docs, and the error named no file")]
    public void Check_NamesIt_AndChecksEveryOtherDoc()
    {
        using var docs = new DocsCase();
        docs.Write("guides/deep.md", Guide + "\n# Deep\n" + Deep);
        docs.Write("guides/other.md", Guide + "\n# Other\n\n[Section](./deep.md#section)\n[Gone](./gone.md)\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("guides/deep.md", output);
        Assert.Contains(Refused, output);
        Assert.Contains("Broken link: ./gone.md", output);
        Assert.Contains("Found 2 errors, 0 warnings", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("one doc nested too deep to parse stopped every command that scans the docs, and the error named no file")]
    public void Check_NamesALegacyFutureFeature()
    {
        using var docs = new DocsCase();
        docs.Write("project/future-features/idea.md", CheckDocumentTests.Idea + Deep);

        Assert.Contains(Refused, docs.Expect(1, "check").Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("one doc nested too deep to parse stopped every command that scans the docs, and the error named no file")]
    [InlineData("acme Axioms")]
    [InlineData("acme Principles")]
    public void Check_NeverRefutesASlugThatAnUnparsableListMayDeclare(string title)
    {
        using var docs = new DocsCase();
        docs.WriteFile("skills/engineering/acme-principles/SKILL.md", "# Principles\n\n## Design\n\n- [acme-simple](resources/acme-simple.md) - Now.\n");
        docs.Write("reference/axioms.md", Guide + "\n# acme Axioms\n\n## acme-time\n");
        docs.Write("reference/retired.md", Guide + "\n# acme Retired Principles\n\n| Slug | Statement |\n| --- | --- |\n");
        docs.Write("reference/principles.md", Guide + "\n# acme Principles\n");
        File.AppendAllText(docs.Doc(title == "acme Axioms" ? "reference/axioms.md" : "reference/principles.md"), Deep);
        docs.Write("project/decisions/001-one.md",
            "---\narea: project\ntype: decision\nstatus: accepted\ndate: 2025-01-15\napplies: acme-more\n---\n\n# One\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains($"which dydo cannot confirm: the document titled '{title}' has a part dydo does not read", output);
        Assert.Contains("Found 1 errors, 1 warnings", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("one doc nested too deep to parse stopped every command that scans the docs, and the error named no file")]
    public void Fix_LeavesItAlone_AndRepairsTheOthers()
    {
        using var docs = new DocsCase();
        var deep = Guide + "\n# Deep\n\n[[other]]\n" + Deep;
        docs.Write("guides/Deep Doc.md", deep);
        docs.Write("guides/other.md", Guide + "\n# Other\n\n[[index]]\n");

        var (_, output) = docs.Expect(0, "fix");

        Assert.Equal(deep, docs.Read("guides/Deep Doc.md"));
        Assert.Contains("guides/Deep Doc.md - " + Refused, output);
        Assert.Contains("[index](../index.md)", docs.Read("guides/other.md"));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("one doc nested too deep to parse stopped every command that scans the docs, and the error named no file")]
    public void Graph_SaysWhoseLinksAreMissing_AndIndexIsStillWritten()
    {
        using var docs = new DocsCase();
        docs.Write("guides/deep.md", Guide + "\n# Deep\n" + Deep);

        Assert.Contains("guides/deep.md: " + Refused, docs.Expect(0, "graph", "stats").Output);
        File.Delete(docs.Doc("index.md"));
        docs.Expect(0, "index");
    }
}
