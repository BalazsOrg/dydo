namespace DynaDocs.Tests.Commands;

using DynaDocs.Services;

[Collection("Integration")]
[Trait("Job", "trap: DYD-1815 scan exclusions hid distinct case and literal-backslash siblings from check and fix")]
public sealed class ScanExclusionTests
{
    private const string Config = """
        {"version":1,"structure":{"root":"dydo"},
         "scanExclude":["_system/.local/","agents/","Guides/","notes/a/b/"]}
        """;

    [SkippableTheory]
    [InlineData("Guides", "guides")]
    [InlineData("notes/a/b", @"notes/a\b")]
    [InlineData("agents", "Agents")]
    [InlineData("agents/workspace", @"agents\workspace")]
    public void Check_ExplicitScopeReportsTheDistinctSibling(string excluded, string sibling)
    {
        using var project = new DocsProject(Config);
        var scope = WriteDistinctSiblings(project, excluded, sibling);

        var (checkCode, report) = DydoCli.RunCombined("check", scope);

        Assert.True(checkCode == 1, $"check exited {checkCode}, expected 1:\n{report}");
        Assert.Contains("Guide File.md", report);
        Assert.Contains("Missing frontmatter", report);
    }

    [SkippableTheory]
    [InlineData("Guides", "guides")]
    [InlineData("notes/a/b", @"notes/a\b")]
    [InlineData("agents", "Agents")]
    [InlineData("agents/workspace", @"agents\workspace")]
    public void Fix_ExplicitScopeRenamesAndReportsTheDistinctSibling(string excluded, string sibling)
    {
        using var project = new DocsProject(Config);
        var scope = WriteDistinctSiblings(project, excluded, sibling);

        var (fixCode, fixes) = DydoCli.RunCombined("fix", scope);

        Assert.True(fixCode == 0, $"fix exited {fixCode}, expected 0:\n{fixes}");
        Assert.Contains("guide-file.md - Add frontmatter", fixes);
        Assert.Equal("# Guide\n", project.Read($"{sibling}/guide-file.md"));
        Assert.Equal("# Scratch\n", project.Read($"{excluded}/Scratch File.md"));
    }

    [Fact]
    public void Fix_HonorsBuiltInsAndEachConfiguredPrefix()
    {
        using var project = new DocsProject("""
            {"version":1,"structure":{"root":"dydo"},"scanExclude":["Guides/","guides/","notes/draft"]}
            """);
        project.Write("Guides/First Doc.md", "# First\n");
        project.Write("guides/Second Doc.md", "# Second\n");
        project.Write("Notes/drafts/Third Doc.md", "# Third\n");
        project.Write("agents/Work Product.md", "# Scratch\n");
        project.Write("_system/.local/Local Doc.md", "# Local\n");

        var (code, output) = DydoCli.RunCombined("fix", project.Docs);

        Assert.True(code == 0, $"fix exited {code}, expected 0:\n{output}");
        Assert.DoesNotContain("Add frontmatter", output);
        Assert.Equal("# First\n", project.Read("Guides/First Doc.md"));
        Assert.Equal("# Second\n", project.Read("guides/Second Doc.md"));
        Assert.Equal("# Third\n", project.Read("Notes/drafts/Third Doc.md"));
        Assert.Equal("# Scratch\n", project.Read("agents/Work Product.md"));
        Assert.Equal("# Local\n", project.Read("_system/.local/Local Doc.md"));
    }

    [SkippableTheory]
    [InlineData("Guides", "guides")]
    [InlineData("notes/a/b", @"notes/a\b")]
    public void FolderEnumeration_OnlyOmitsTheExcludedTree(string excluded, string sibling)
    {
        using var project = new DocsProject(Config);
        project.Write($"{excluded}/child/doc.md", "# Scratch\n");
        Skip.If(Directory.Exists(project.DocPath(sibling)), "Both spellings name the same folder on this filesystem.");
        project.Write($"{sibling}/child/doc.md", "# Guide\n");

        var folders = new DocScanner(new MarkdownParser()).GetAllFolders(project.Docs);

        Assert.Contains(project.DocPath(sibling), folders);
        Assert.Contains(project.DocPath($"{sibling}/child"), folders);
        Assert.DoesNotContain(project.DocPath(excluded), folders);
        Assert.DoesNotContain(project.DocPath($"{excluded}/child"), folders);
    }

    private static string WriteDistinctSiblings(DocsProject project, string excluded, string sibling)
    {
        project.Write($"{excluded}/Scratch File.md", "# Scratch\n");
        var scope = project.DocPath(sibling);
        Skip.If(Directory.Exists(scope), "Both spellings name the same folder on this filesystem.");
        project.Write($"{sibling}/Guide File.md", "# Guide\n");
        return scope;
    }
}
