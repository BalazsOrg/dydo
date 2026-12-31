namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

public sealed class FixCommandTests
{
    private const string Guide = DocsCase.Guide;
    private const string Target = "---\narea: reference\ntype: reference\n---\n\n# Target\n";

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo fix (filename normalization to writing-docs.md kebab-case)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo fix (filename normalization to writing-docs.md kebab-case)")]
    public void AFileName_IsNormalizedToKebabCase()
    {
        using var docs = new DocsCase();
        docs.Write("guides/Other Thing.md", Guide + "\n# Other\n");
        docs.Write("guides/MyTask.md", Guide + "\n# Task\n");

        docs.Expect(0, "fix");

        Assert.False(docs.Exists("guides/Other Thing.md"));
        Assert.Equal(Guide + "\n# Other\n", docs.Read("guides/other-thing.md"));
        Assert.Equal(Guide + "\n# Task\n", docs.Read("guides/my-task.md"));
        docs.Expect(0, "check");
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("dydo fix renamed a file onto an existing kebab-case file and lost it")]
    [Trait("Job", "trap: dydo fix renamed a file onto an existing kebab-case file and lost it")]
    public void ARename_NeverOverwritesAnExistingFile()
    {
        using var docs = new DocsCase();
        docs.Write("guides/My Task.md", Guide + "\n# First\n");
        docs.Write("guides/my-task.md", Guide + "\n# Existing\n");

        docs.Expect(1, "fix");

        Assert.Equal(Guide + "\n# First\n", docs.Read("guides/My Task.md"));
        Assert.Equal(Guide + "\n# Existing\n", docs.Read("guides/my-task.md"));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo fix (wikilink conversion to writing-docs.md relative links)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo fix (wikilink conversion to writing-docs.md relative links)")]
    public void AResolvableWikilink_BecomesARelativeLink()
    {
        using var docs = new DocsCase();
        var target = docs.Write("reference/target.md", Target);
        docs.Write("guides/source.md", Guide + "\n# Source\n\nSee [[target]] and [[nowhere]].\n");
        var targetBytes = File.ReadAllBytes(target);

        docs.Run("fix");

        var source = docs.Read("guides/source.md");
        Assert.Contains("[target](../reference/target.md)", source);
        Assert.Contains("[[nowhere]]", source);
        Assert.Equal(targetBytes, File.ReadAllBytes(target));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("writing-docs.md (folder meta pages are optional and authored) and documentation-model.md (dydo fix applies supported repairs only): fix on a valid project writes nothing")]
    [Trait("Job", "contract: writing-docs.md (folder meta pages are optional and authored) and documentation-model.md (dydo fix applies supported repairs only): fix on a valid project writes nothing")]
    public void AValidProject_IsLeftByteForByte()
    {
        using var docs = new DocsCase();
        docs.Write("guides/tutorials/first.md", Guide + "\n# First\n\nAn optional summary.\n");
        docs.Write("guides/second.md", Guide + "\n# Second\n\n- A list right after the title\n");
        docs.Write("guides/custom/_index.md", "# Custom navigation\n");
        docs.Write("guides/custom/_custom.md", "---\narea: guides\ntype: folder-meta\n---\n\n# Custom\n");
        docs.Write("agents/sample/modes/Code Writer.md", "# code-writer");
        var before = docs.Snapshot();

        docs.Expect(0, "fix");

        Assert.Equal(before, docs.Snapshot());
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("documentation-model.md (a document without frontmatter needs a manual repair; fix leaves it)")]
    [Trait("Job", "contract: documentation-model.md (a document without frontmatter needs a manual repair; fix leaves it)")]
    public void ADocumentWithoutFrontmatter_IsLeftForAManualRepair()
    {
        using var docs = new DocsCase();
        var path = docs.Write("guides/needs-manual.md", "# Needs Manual Fix\n");

        docs.Run("fix");

        Assert.Equal("# Needs Manual Fix\n", File.ReadAllText(path));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a dydo fix that failed, even with a scan exclusion to restore, or one that changed nothing in it, still rewrote dydo.json and dropped members it does not model")]
    [Trait("Job", "trap: DYD-134 a dydo fix that failed, even with a scan exclusion to restore, or one that changed nothing in it, still rewrote dydo.json and dropped members it does not model")]
    [InlineData(false)]
    [InlineData(true)]
    public void AFixThatFailsOrChangesNothing_KeepsTheConfigBytes(bool fails)
    {
        var excludes = fails ? "\"agents/\"" : "\"_system/.local/\",\"agents/\"";
        using var docs = new DocsCase("{\"version\":1,\"structure\":{\"root\":\"dydo\"},\"scanExclude\":[" + excludes + "],"
            + "\"models\":{\"agents\":{\"reviewer\":\"strong\"}},\"unrelated\":{\"sentinel\":[3,1,4]}}");
        if (fails)
        {
            docs.Write("guides/Bad Name.md", Guide + "\n# Bad Name\n");
            docs.Write("guides/bad-name.md", Guide + "\n# Existing\n");
        }
        var before = File.ReadAllBytes(docs.At("dydo.json"));

        docs.Expect(fails ? 1 : 0, "fix");

        Assert.Equal(before, File.ReadAllBytes(docs.At("dydo.json")));
        Assert.Empty(Directory.GetFiles(docs.Root, "dydo.json*.tmp"));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a malformed dydo.json read as absent made dydo fix drop the project's scanExclude and rename an excluded file, or find no docs under a custom root")]
    [Trait("Job", "trap: DYD-1743 a malformed dydo.json read as absent made dydo fix drop the project's scanExclude and rename an excluded file, or find no docs under a custom root")]
    [InlineData("dydo")]
    [InlineData("docs")]
    public void AMalformedConfig_StopsFix_NamingIt(string root)
    {
        using var docs = new DocsCase();
        if (root != "dydo") Directory.Move(docs.Docs, docs.At(root));
        var draft = docs.WriteFile($"{root}/drafts/Bad Name.md", "# Draft\n");
        docs.WriteFile("dydo.json", $"{{\"version\":1,\"structure\":{{\"root\":\"{root}\"}},\"scanExclude\":[\"_system/.local/\",\"agents/\",\"drafts/\"]");

        var (_, output) = docs.Expect(2, "fix");

        Assert.True(File.Exists(draft), "fix renamed an excluded file");
        Assert.Contains("dydo.json", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a structure.root running through a file sent fix to the legacy docs/ fallback, and made dydo index <folder> rewrite that file")]
    [Trait("Job", "trap: DYD-1743 a structure.root running through a file sent fix to the legacy docs/ fallback, and made dydo index <folder> rewrite that file")]
    [InlineData("fix")]
    [InlineData("index", "docs")]
    public void ARootThroughAFile_StopsTheCommand_NamingTheConfig(params string[] args)
    {
        using var docs = new DocsCase("""{"version":1,"structure":{"root":"docs/index.md"},"scanExclude":["_system/.local/","agents/"]}""");
        Directory.Move(docs.Docs, docs.At("docs"));
        var before = docs.Snapshot();

        var (_, output) = docs.Expect(2, args);

        Assert.Equal(before, docs.Snapshot());
        Assert.Contains("dydo.json", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo fix <path> (a file: only it is repaired; its links resolve against the whole tree)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo fix <path> (a file: only it is repaired; its links resolve against the whole tree)")]
    public void AFileScope_RepairsOnlyThatFile()
    {
        using var docs = new DocsCase();
        docs.Write("reference/target.md", Target);
        const string text = Guide + "\n# Selected\n\nSee [[target]].\n";
        docs.Write("guides/Selected File.md", text);
        var unrelated = docs.Write("guides/Unrelated File.md", text);

        docs.Expect(0, "fix", docs.Doc("guides/Selected File.md"));

        Assert.False(docs.Exists("guides/Selected File.md"));
        Assert.Contains("[target](../reference/target.md)", docs.Read("guides/selected-file.md"));
        Assert.Equal(text, File.ReadAllText(unrelated));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo fix <path> (a folder: only its docs are repaired, scanExclude still applies, and a path outside the docs tree is exit 2)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo fix <path> (a folder: only its docs are repaired, scanExclude still applies, and a path outside the docs tree is exit 2)")]
    [InlineData("dydo/guides", 0)]
    [InlineData("outside", 2)]
    public void AFolderScope_RepairsOnlyItsDocs(string scope, int exit)
    {
        using var docs = new DocsCase("""{"version":1,"structure":{"root":"dydo"},"scanExclude":["_system/.local/","agents/","guides/excluded/"]}""");
        docs.Write("reference/target.md", Target);
        docs.Write("guides/Selected File.md", Guide + "\n# Selected\n\nSee [[target]].\n");
        docs.Write("reference/Outside File.md", Guide + "\n# Outside\n");
        docs.Write("guides/excluded/Excluded File.md", Guide + "\n# Excluded\n");
        Directory.CreateDirectory(docs.At("outside"));

        docs.Expect(exit, "fix", scope);

        Assert.Equal(exit == 0, docs.Exists("guides/selected-file.md"));
        if (exit == 0) Assert.Contains("[target](../reference/target.md)", docs.Read("guides/selected-file.md"));
        Assert.True(docs.Exists("reference/Outside File.md"));
        Assert.True(docs.Exists("guides/excluded/Excluded File.md"));
    }

    [SkippableTheory]
    [Feature("dydo.docs"), EndToEndTest, Trap("on a case-sensitive filesystem fix on dydo/guides also renamed in its case twin dydo/Guides, or chose the twin's file")]
    [Trait("Job", "trap: DYD-1744 on a case-sensitive filesystem fix on dydo/guides also renamed in its case twin dydo/Guides, or chose the twin's file")]
    [InlineData("dydo/guides")]
    [InlineData("dydo/guides/same-name.md")]
    public void AScope_LeavesItsCaseTwinAlone(string scope)
    {
        using var docs = new DocsCase();
        docs.Write("guides/same-name.md", Guide + "\n# Same\n");
        Directory.CreateDirectory(docs.Doc("Guides"));
        Skip.If(Directory.GetDirectories(docs.Docs, "?uides").Length < 2, "The filesystem folds case.");
        docs.Write("Guides/same-name.md", "# Twin without frontmatter\n");
        docs.Write("Guides/Twin File.md", Guide + "\n# Twin\n");

        docs.Expect(0, "fix", scope);

        Assert.True(docs.Exists("Guides/Twin File.md"));
    }

    [SkippableFact]
    [Feature("dydo.casefold"), EndToEndTest, Trap("on a case-folding volume a file scope spelled in another case selected nothing")]
    [Trait("Job", "trap: DYD-1810 on a case-folding volume a file scope spelled in another case selected nothing")]
    public void AFileScopeSpelledInAnotherCase_SelectsTheStoredFile()
    {
        using var docs = new DocsCase();
        docs.Write("guides/stored.md", Guide + "\n# Stored\n\nSee [[target]].\n");
        docs.Write("reference/target.md", Target);
        Skip.IfNot(File.Exists(docs.Doc("GUIDES/STORED.md")), "The filesystem keeps case.");

        docs.Expect(0, "fix", "dydo/GUIDES/STORED.md");

        Assert.Contains("[target](../reference/target.md)", docs.Read("guides/stored.md"));
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("off Windows fix on a folder named a\\b also renamed in the nested folder a/b")]
    [Trait("Job", "trap: DYD-1813 off Windows fix on a folder named a\\b also renamed in the nested folder a/b")]
    public void AFolderWithABackslashInItsName_IsNotTheNestedLookalike()
    {
        Skip.If(OperatingSystem.IsWindows(), "A backslash is a separator on Windows.");
        using var docs = new DocsCase();
        const string text = Guide + "\n# Leaf\n";
        docs.Write("guides/a\\b/Leaf File.md", text);
        docs.Write("guides/a/b/Leaf File.md", text);

        docs.Expect(0, "fix", "dydo/guides/a\\b");

        Assert.True(docs.Exists("guides/a\\b/leaf-file.md"));
        Assert.True(docs.Exists("guides/a/b/Leaf File.md"));
    }
}
