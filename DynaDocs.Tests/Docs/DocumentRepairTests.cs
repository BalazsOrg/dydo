namespace DynaDocs.Tests.Docs;

using System.Text;
using Dytest.TestTags;

public sealed class DocumentRepairTests
{
    private const string Guide = DocsCase.Guide + "\n# Guide\n\n";

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("the encoding advice widened a scoped retry to unrelated files")]
    [Trait("Job", "trap: DYD-4940 the encoding advice widened a scoped retry to unrelated files")]
    [InlineData("dydo/guides/My Notes.md", "My Notes.md")]
    [InlineData("dydo/guides", "my-notes.md")]
    [InlineData(null, "my-notes.md")]
    public void EncodingAdvice_KeepsTheOriginalScope(string? scope, string name)
    {
        using var docs = new DocsCase();
        const string text = Guide + "Résumé [[index]]\n";
        var page = docs.WriteFile("dydo/guides/" + name, text, Encoding.Latin1);
        string[] command = scope == null ? ["fix"] : ["fix", scope];
        var before = docs.Snapshot();

        var (_, message) = docs.Expect(1, command);

        Assert.Equal(before, docs.Snapshot());
        Assert.Contains("original", message);
        Assert.Contains("same directory", message);
        Assert.DoesNotContain("run 'dydo fix' again", message);
        var other = docs.Write("reference/Other Page.md", text);
        File.WriteAllText(page, text);
        docs.Expect(0, command);
        Assert.Contains("[index](../index.md)", docs.Read("guides/my-notes.md"));
        if (scope != null) Assert.Equal(text, File.ReadAllText(other));
        else Assert.Contains("[index](../index.md)", docs.Read("reference/other-page.md"));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("check and fix gave invalid names or stripped the navigation marker")]
    [Trait("Job", "trap: DYD-5184, DYD-5185 and DYD-297 check and fix gave invalid names or stripped the navigation marker")]
    [InlineData("project/future-features", "_Future Features.md", "_future-features.md", true)]
    [InlineData("guides/api", "_API.md", "_api.md", false)]
    [InlineData("guides", "1. Getting Started.md", "1-getting-started.md", false)]
    [InlineData("guides", "r&d.md", "r-d.md", true)]
    public void CheckAndFix_AgreeOnAValidName(string folder, string name, string expected, bool scoped)
    {
        using var docs = new DocsCase();
        var text = name.StartsWith('_')
            ? "---\narea: project\ntype: folder-meta\n---\n\n# Navigation\n"
            : Guide + "[[index]]\n";
        var file = docs.Write($"{folder}/{name}", text);
        var before = docs.Snapshot();

        var (_, diagnostic) = docs.Expect(1, scoped ? ["check", file] : ["check"]);
        Assert.Contains($"Filename should be kebab-case: {expected}", diagnostic);
        Assert.Equal(before, docs.Snapshot());
        docs.Expect(0, scoped ? ["fix", file] : ["fix"]);
        Assert.Equal(expected, Path.GetFileName(Assert.Single(Directory.GetFiles(docs.Doc(folder)))));
        Assert.Equal(text.Replace("[[index]]", "[index](../index.md)"), docs.Read($"{folder}/{expected}"));
        docs.Expect(0, "check");
        var fixedTree = docs.Snapshot();
        docs.Expect(0, "fix");
        Assert.Equal(fixedTree, docs.Snapshot());
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("fix moved a file to an empty or still invalid name, then conflicted with itself")]
    [Trait("Job", "trap: DYD-5184 and DYD-297 fix moved a file to an empty or still invalid name, then conflicted with itself")]
    [InlineData("---.md")]
    [InlineData("Összefoglaló.md")]
    public void NoSafeName_LeavesTheFileForItsAuthor(string name)
    {
        using var docs = new DocsCase();
        var file = docs.Write("guides/" + name, Guide + "[[index]]\n");
        var before = docs.Snapshot();

        var (_, check) = docs.Expect(1, "check", file);
        Assert.Contains("Filename should be kebab-case" + Environment.NewLine, check);
        var (_, fix) = docs.Expect(1, "fix", file);
        Assert.Contains("NEEDS MANUAL FIX", fix);
        Assert.DoesNotContain("Rename conflict", fix);
        Assert.Contains("Fixed 0 issues", fix);
        Assert.Equal(before, docs.Snapshot());
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("fix escaped the words of a heading instead of writing its anchor")]
    [Trait("Job", "trap: DYD-4406 fix escaped the words of a heading instead of writing its anchor")]
    public void Fix_UsesTheTargetHeadingAndKeepsTheLabel()
    {
        using var docs = new DocsCase();
        docs.Write("guides/target.md", Guide + "## Some Heading\n");
        var page = docs.Write("guides/source.md", Guide + "[[target#Some Heading]] [[target#some-heading|read]]\n");

        docs.Expect(0, "fix", page);

        Assert.Equal(Guide + "[target#Some Heading](./target.md#some-heading) [read](./target.md#some-heading)\n", File.ReadAllText(page));
        docs.Expect(0, "check");
        var before = docs.Snapshot();
        docs.Expect(0, "fix");
        Assert.Equal(before, docs.Snapshot());
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("fix claimed success for a link to a heading that did not exist")]
    [Trait("Job", "trap: DYD-4406 fix claimed success for a link to a heading that did not exist")]
    public void AnUnknownHeading_StaysForManualRepair()
    {
        using var docs = new DocsCase();
        docs.Write("guides/target.md", Guide);
        docs.Write("guides/source.md", Guide + "[[target#Some Heading]]\n");
        var before = docs.Snapshot();

        var (_, output) = docs.Expect(0, "fix");

        Assert.Contains("NEEDS MANUAL FIX", output);
        Assert.Contains("[[target#Some Heading]]", output);
        Assert.Equal(before, docs.Snapshot());
    }
}
