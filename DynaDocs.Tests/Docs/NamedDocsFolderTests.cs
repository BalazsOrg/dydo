namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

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
    [Feature("dydo.docs"), EndToEndTest, Trap("fix and index wrote to an unrelated docs/, and graph answered from it, when the folder dydo.json names was missing or had no index.md")]
    [Trait("Job", "trap: DYD-5111 fix and index wrote to an unrelated docs/, and graph answered from it, when the folder dydo.json names was missing or had no index.md")]
    [InlineData(false, "fix", "docs/guides/a.md")]
    [InlineData(false, "index", "docs")]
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
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo index is the cure for a named folder without an index.md, and writes it there")]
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
    [Feature("dydo.docs"), EndToEndTest, Edge("docs/ is used when no folder is named")]
    [Trait("Job", "edge: DYD-5111 docs/ is used when no folder is named")]
    [InlineData(Unnamed, "fix")]
    [InlineData(Unnamed, "graph", "stats")]
    public void DocsIsUsed_WhenNoFolderIsNamed(string config, params string[] command)
    {
        _docs.WriteFile("dydo.json", config);

        var (_, output) = _docs.Expect(0, command);

        Assert.DoesNotContain("knowledge", output);
        if (command[0] == "fix") Assert.DoesNotContain("[[b]]", File.ReadAllText(_docs.At("docs/guides/a.md")));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a project that names no root and keeps its docs in docs/ was sent to a dydo/ that was empty or held only local state")]
    [Trait("Job", "trap: DYD-5120 a project that names no root and keeps its docs in docs/ was sent to a dydo/ that was empty or held only local state")]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData("\"structure\":{},", false)]
    [InlineData("\"structure\":{\"root\":\"\"},", true)]
    public void WithoutANamedRoot_AnUnindexedDefaultFolder_ChangesNothing(string structure, bool localState)
    {
        _docs.WriteFile("dydo.json", $$"""{"version":1,{{structure}}"scanExclude":["_system/.local/","agents/"]}""");
        Directory.CreateDirectory(_docs.Docs);
        if (localState) _docs.Write("_system/.local/state.json", "{}");

        Assert.Contains("[[b]]", _docs.Expect(1, "check").Output);
        _docs.Expect(0, "fix");
        _docs.Expect(0, "check");
        _docs.Expect(0, "graph", "docs/guides/b.md", "--incoming");
        _docs.Expect(0, "graph", "stats");
        var before = File.ReadAllText(_docs.At("docs/index.md"));
        _docs.Expect(2, "index");

        Assert.Equal(before, File.ReadAllText(_docs.At("docs/index.md")));
        Assert.False(_docs.Exists("index.md"));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Edge("a project that names no root and has no docs/ gets the answers it had before")]
    [Trait("Job", "edge: DYD-5120 a project that names no root and has no docs/ gets the answers it had before")]
    public void WithoutANamedRoot_AndWithoutDocs_NothingIsWritten()
    {
        _docs.WriteFile("dydo.json", Unnamed);
        Directory.Delete(_docs.At("docs"), recursive: true);
        Directory.CreateDirectory(_docs.Docs);
        var before = _docs.Snapshot();

        Assert.Contains("No docs folder found.", _docs.Expect(0, "check").Output);
        foreach (var command in new[] { new[] { "fix" }, ["index"], ["graph", "stats"] })
            Assert.Contains("Could not find docs folder.", _docs.Expect(2, command).Output);

        Assert.Equal(before, _docs.Snapshot());
    }
}
