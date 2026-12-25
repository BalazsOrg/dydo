namespace DynaDocs.Tests.Docs;

[Collection("Integration")]
public sealed class RepositoryBoundaryTests : IDisposable
{
    private const string Valid = """{"version":1,"structure":{"root":"dydo"},"scanExclude":[]}""";
    private const string Unparsable = """{"version":1,"structure":{"root":"dydo"},""";
    private const string RootThroughAFile = """{"version":1,"structure":{"root":"dydo/index.md"},"scanExclude":[]}""";

    private readonly DocsCase _docs = new();

    public void Dispose() => _docs.Dispose();

    [Theory]
    [InlineData(Valid, "git init")]
    [InlineData(Unparsable, "git init")]
    [InlineData(RootThroughAFile, "git init")]
    [InlineData(Unparsable, "git file")]
    [Trait("Job", "trap: DYD-1791 a nested repository's own docs/ was checked as the enclosing project's, or not at all for that project's broken dydo.json")]
    public void ANestedRepository_IsCheckedByItself(string enclosing, string form)
    {
        var nested = Repository("vendor/lib", form);
        _docs.WriteFile("vendor/lib/docs/index.md", DocsCase.Hub);
        _docs.WriteFile("dydo.json", enclosing);
        Environment.CurrentDirectory = nested;

        var (_, output) = _docs.Run("check");

        Assert.Contains($"Checking {Path.Combine(nested, "docs")}", output);
        Assert.DoesNotContain("dydo.json", output);
    }

    [Theory]
    [InlineData(Valid)]
    [InlineData(Unparsable)]
    [InlineData(RootThroughAFile)]
    [Trait("Job", "trap: DYD-1791 dydo fix on one file of a nested repository walked on into the enclosing project, rewrote its dydo.json, or stopped on it")]
    public void FixingOneFileOfANestedRepository_StaysInIt(string enclosing)
    {
        Repository("dydo/inner", "git init");
        var file = _docs.Write("inner/notes/a.md", DocsCase.Guide + "\n# A\n\nSee [[b]].\n");
        _docs.Write("inner/notes/b.md", DocsCase.Guide + "\n# B\n");
        _docs.WriteFile("dydo.json", enclosing);

        _docs.Expect(0, "fix", file);

        Assert.Contains("](./b.md)", File.ReadAllText(file));
        Assert.Equal(enclosing, File.ReadAllText(_docs.At("dydo.json")));
    }

    [Theory]
    [InlineData("an ordinary folder", Unparsable)]
    [InlineData("a submodule", Unparsable)]
    [InlineData("a nested repository's own dydo.json", Valid)]
    [Trait("Job", "contract: configuration.md dydo.json: a malformed dydo.json that applies is an error; an ordinary folder and a submodule are their project's, a nested repository reads its own")]
    public void ABrokenDydoJsonThatApplies_StillStopsCheck(string where, string enclosing)
    {
        var folder = Directory.CreateDirectory(_docs.At("vendor/lib")).FullName;
        if (where == "a submodule")
            Submodule("vendor/lib");
        if (where == "a nested repository's own dydo.json")
        {
            Repository("vendor/lib", "git init");
            _docs.WriteFile("vendor/lib/dydo.json", Unparsable);
            folder = Directory.CreateDirectory(_docs.At("vendor/lib/src")).FullName;
        }
        _docs.WriteFile("dydo.json", enclosing);
        Environment.CurrentDirectory = folder;

        var (code, output) = _docs.Run("check");

        Assert.True(code != 0 && output.Contains("dydo.json"), $"{where}: exit {code}\n{output}");
    }

    [Fact]
    [Trait("Job", "trap: DYD-1791 the boundary must not take a project's scanExclude from a docs folder that is a repository of its own")]
    public void ADocsFolderThatIsItsOwnRepository_KeepsTheProjectsConfig()
    {
        Repository("dydo", "git init");
        _docs.Write("drafts/Not Kebab.md", "# Draft\n");
        _docs.WriteFile("dydo.json", """{"version":1,"structure":{"root":"dydo"},"scanExclude":["_system/.local/","agents/","drafts/"]}""");

        _docs.Run("fix");
        var (_, output) = _docs.Run("check");

        Assert.True(_docs.Exists("drafts/Not Kebab.md"));
        Assert.DoesNotContain("Not Kebab", output);
    }

    private string Repository(string relative, string form)
    {
        var folder = Directory.CreateDirectory(_docs.At(relative)).FullName;
        if (form == "git file")
            _docs.GitIn(folder, "init", "-q", "--separate-git-dir", Path.Combine(_docs.Scratch, "apart.git"));
        else
            _docs.GitIn(folder, "init", "-q");
        return folder;
    }

    private void Submodule(string relative)
    {
        var source = Directory.CreateDirectory(Path.Combine(_docs.Scratch, "library")).FullName;
        _docs.GitIn(source, "init", "-q");
        _docs.GitIn(source, "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "commit", "-q", "--allow-empty", "-m", "seed");
        _docs.Git("init", "-q");
        Directory.Delete(_docs.At(relative));
        _docs.Git("-c", "protocol.file.allow=always", "submodule", "add", "-q", source, relative);
    }
}
