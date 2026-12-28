namespace DynaDocs.Tests.Docs;

/// <summary>A project whose dydo.json names knowledge/, which is missing or has no index.md, beside a docs/ that nobody named.</summary>
public sealed class NamedDocsFolderTests : IDisposable
{
    private const string Named = """{"version":1,"structure":{"root":"knowledge"},"scanExclude":["_system/.local/","agents/"]}""";
    private const string Unnamed = """{"version":1,"scanExclude":["_system/.local/","agents/"]}""";

    private readonly DocsCase _docs = new(Named);

    public NamedDocsFolderTests()
    {
        Directory.Delete(_docs.Docs, recursive: true);
        _docs.WriteFile("docs/index.md", DocsCase.Hub);
        _docs.WriteFile("docs/guides/a.md", DocsCase.Guide + "\n# A\n\nSee [[b]].\n");
        _docs.WriteFile("docs/guides/b.md", DocsCase.Guide + "\n# B\n\nText.\n");
        _docs.WriteFile("docs/guides/My Notes.md", DocsCase.Guide + "\n# My notes\n\nText.\n");
    }

    public void Dispose() => _docs.Dispose();

    [Theory]
    [Trait("Job", "trap: DYD-5111 fix and index wrote to an unrelated docs/, and graph answered from it, when the folder dydo.json names was missing or had no index.md")]
    [InlineData(false, "fix")]
    [InlineData(false, "fix", "docs")]
    [InlineData(false, "index")]
    [InlineData(false, "graph", "docs/guides/b.md", "--incoming")]
    [InlineData(false, "graph", "stats")]
    [InlineData(true, "fix")]
    [InlineData(true, "fix", "knowledge")]
    [InlineData(true, "graph", "docs/guides/b.md", "--incoming")]
    [InlineData(true, "graph", "stats")]
    public void ANamedFolderThatCannotBeUsed_StopsTheCommand_AndNothingChanges(bool there, params string[] command)
    {
        if (there) _docs.WriteFile("knowledge/guides/My Page.md", DocsCase.Guide + "\n# My page\n\nText.\n");
        var before = _docs.Snapshot();

        var (_, output) = _docs.Expect(2, command);

        Assert.Contains(there ? "knowledge/index.md is missing" : "There is no folder knowledge/", output);
        Assert.Equal(before, _docs.Snapshot());
    }

    [Fact]
    [Trait("Job", "contract: DYD-5111 dydo index is the cure for a named folder without an index.md, and writes it there")]
    public void Index_WritesTheMissingIndex_IntoTheNamedFolder()
    {
        _docs.WriteFile("knowledge/guides/k.md", DocsCase.Guide + "\n# K\n\nText.\n");
        var before = _docs.Snapshot();

        _docs.Expect(0, "index");

        var after = _docs.Snapshot();
        Assert.Equal(["knowledge/index.md"], after.Keys.Except(before.Keys).Select(path => path.Replace('\\', '/')));
        Assert.All(before, file => Assert.Equal(file.Value, after[file.Key]));
        _docs.Expect(0, "graph", "stats");
    }

    [Theory]
    [Trait("Job", "edge: DYD-5111 a folder or file given by hand is still used, and so is docs/ when no folder is named")]
    [InlineData(Named, "index", "docs")]
    [InlineData(Named, "fix", "docs/guides/a.md")]
    [InlineData(Unnamed, "fix")]
    [InlineData(Unnamed, "index")]
    [InlineData(Unnamed, "graph", "stats")]
    public void DocsIsUsed_WhenItIsAskedFor_OrNoFolderIsNamed(string config, params string[] command)
    {
        _docs.WriteFile("dydo.json", config);

        var (_, output) = _docs.Expect(0, command);

        Assert.DoesNotContain("knowledge", output);
        if (command[0] == "fix") Assert.DoesNotContain("[[b]]", File.ReadAllText(_docs.At("docs/guides/a.md")));
    }
}
