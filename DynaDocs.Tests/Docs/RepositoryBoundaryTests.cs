namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class RepositoryBoundaryTests : IDisposable
{
    private const string Valid = """{"version":1,"structure":{"root":"dydo"},"scanExclude":[]}""";
    private const string Unparsable = """{"version":1,"structure":{"root":"dydo"},""";
    private const string RootThroughAFile = """{"version":1,"structure":{"root":"dydo/index.md"},"scanExclude":[]}""";
    private const string DraftsExcluded = """{"version":1,"structure":{"root":"dydo"},"scanExclude":["_system/.local/","agents/","drafts/"]}""";

    private readonly DocsCase _docs = new();

    public void Dispose() => _docs.Dispose();

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a nested repository's own docs/ was checked as the enclosing project's, or not at all for that project's broken dydo.json")]
    [InlineData(Valid, "beside")]
    [InlineData(Unparsable, "beside")]
    [InlineData(RootThroughAFile, "beside")]
    [InlineData(Unparsable, "inside a repository")]
    [InlineData(Unparsable, "git file")]
    [Trait("Job", "trap: DYD-1791 a nested repository's own docs/ was checked as the enclosing project's, or not at all for that project's broken dydo.json")]
    public void ANestedRepository_IsCheckedByItself(string enclosing, string form)
    {
        if (form == "inside a repository") _docs.Repository(".");
        var nested = _docs.Repository("vendor/lib", form == "git file" ? ["--separate-git-dir", Path.Combine(_docs.Scratch, "apart.git")] : []);
        _docs.WriteFile("vendor/lib/docs/index.md", DocsCase.Hub);
        _docs.WriteFile("dydo.json", enclosing);
        Environment.CurrentDirectory = nested;

        var (_, output) = _docs.Run("check");

        Assert.Contains($"Checking {Path.Combine(nested, "docs")}", output);
        Assert.DoesNotContain("dydo.json", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("dydo fix on one file of a nested repository walked on into the enclosing project, rewrote its dydo.json, or changed a file with no usable project config")]
    [InlineData(Valid)]
    [InlineData(Unparsable)]
    [InlineData(RootThroughAFile)]
    [Trait("Job", "trap: DYD-1791 dydo fix on one file of a nested repository walked on into the enclosing project, rewrote its dydo.json, or changed a file with no usable project config")]
    public void FixingOneFileOfANestedRepository_StaysInIt(string enclosing)
    {
        _docs.Repository("dydo/inner");
        var file = _docs.Write("inner/notes/a.md", DocsCase.Guide + "\n# A\n\nSee [[b]].\n");
        _docs.Write("inner/notes/b.md", DocsCase.Guide + "\n# B\n");
        _docs.WriteFile("dydo.json", enclosing);

        var valid = enclosing == Valid;
        _docs.Expect(valid ? 0 : 2, "fix", file);

        Assert.Contains(valid ? "](./b.md)" : "[[b]]", File.ReadAllText(file));
        Assert.Equal(enclosing, File.ReadAllText(_docs.At("dydo.json")));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("configuration.md dydo.json: a malformed dydo.json that applies is an error; an ordinary folder, a submodule and a linked worktree are their project's, a nested repository reads its own, and a .git git cannot read hides nothing")]
    [InlineData("an ordinary folder", Unparsable)]
    [InlineData("a submodule", Unparsable)]
    [InlineData("a nested repository's own dydo.json", Valid)]
    [InlineData("a linked worktree without one", Unparsable)]
    [InlineData("a folder whose .git git cannot read", Unparsable)]
    [Trait("Job", "contract: configuration.md dydo.json: a malformed dydo.json that applies is an error; an ordinary folder, a submodule and a linked worktree are their project's, a nested repository reads its own, and a .git git cannot read hides nothing")]
    public void ABrokenDydoJsonThatApplies_StillStopsCheck(string where, string enclosing)
    {
        var folder = where switch
        {
            "a submodule" => _docs.Submodule("vendor/lib"),
            "a linked worktree without one" => _docs.LinkedWorktree("side"),
            "a nested repository's own dydo.json" => _docs.Repository("vendor/lib"),
            _ => Directory.CreateDirectory(_docs.At("vendor/lib")).FullName,
        };
        if (where == "a folder whose .git git cannot read")
            _docs.WriteFile("vendor/lib/.git", "gitdir: /nowhere/at/all\n");
        if (where == "a nested repository's own dydo.json")
        {
            _docs.WriteFile("vendor/lib/dydo.json", Unparsable);
            folder = Directory.CreateDirectory(_docs.At("vendor/lib/src")).FullName;
        }
        _docs.WriteFile("dydo.json", enclosing);
        Environment.CurrentDirectory = folder;

        var (code, output) = _docs.Run("check");

        Assert.True(code != 0 && output.Contains("dydo.json"), $"{where}: exit {code}\n{output}");
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("a linked worktree inside the checkout counted as another project and found no docs")]
    [Trait("Job", "trap: DYD-4697 a linked worktree inside the checkout counted as another project and found no docs")]
    public void ALinkedWorktreeWithoutADydoJson_ChecksItsProjectsDocs()
    {
        Environment.CurrentDirectory = _docs.LinkedWorktree("side");

        var (_, output) = _docs.Run("check");

        Assert.Contains($"Checking {_docs.Docs}", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("dydo fix on one file renamed a file the project excludes, where the docs folder is a repository of its own")]
    [InlineData("project", DraftsExcluded)]
    [InlineData("docs folder", DraftsExcluded)]
    [InlineData("project", Unparsable)]
    [InlineData("docs folder", Unparsable)]
    [Trait("Job", "trap: DYD-4697 dydo fix on one file renamed a file the project excludes, where the docs folder is a repository of its own")]
    public void ADocsFolderThatIsItsOwnRepository_KeepsAnExcludedFile(string from, string config)
    {
        _docs.Repository("dydo");
        var draft = _docs.Write("drafts/Not Kebab.md", "# Draft\n");
        _docs.WriteFile("dydo.json", config);
        if (from == "docs folder")
            Environment.CurrentDirectory = _docs.Docs;

        var (code, output) = _docs.Run("fix", draft);

        Assert.True(code != 0 && File.Exists(draft), $"from the {from}: exit {code}\n{output}");
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("the boundary must not take a project's scanExclude from a docs folder that is a repository of its own")]
    [InlineData("project")]
    [InlineData("docs folder")]
    [Trait("Job", "trap: DYD-1791 the boundary must not take a project's scanExclude from a docs folder that is a repository of its own")]
    public void ADocsFolderThatIsItsOwnRepository_KeepsTheProjectsConfig(string from)
    {
        _docs.Repository("dydo");
        _docs.Write("drafts/Not Kebab.md", "# Draft\n");
        _docs.WriteFile("dydo.json", DraftsExcluded);
        if (from == "docs folder")
            Environment.CurrentDirectory = _docs.Docs;

        _docs.Run("fix");
        var (_, output) = _docs.Run("check");

        Assert.True(_docs.Exists("drafts/Not Kebab.md"));
        Assert.Contains($"Checking {_docs.Docs}", output);
        Assert.DoesNotContain("Not Kebab", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("a nested repository's decisions were judged by the enclosing project's principles")]
    [Trait("Job", "trap: DYD-4697 a nested repository's decisions were judged by the enclosing project's principles")]
    public void ANestedRepository_JudgesItsCitationsWithoutTheOutersPrinciples()
    {
        _docs.WriteFile("skills/engineering/tech-principles/SKILL.md",
            "---\nname: tech-principles\ndescription: x\n---\n\n# Tech principles\n\n## Core\n\n- [tech-outer-rule](resources/tech-outer-rule.md)\n");
        var nested = _docs.Repository("vendor/lib");
        _docs.WriteFile("vendor/lib/docs/index.md", DocsCase.Hub);
        _docs.WriteFile("vendor/lib/docs/project/decisions/001-a.md",
            "---\narea: project\ntype: decision\nstatus: accepted\ndate: 2026-12-25\napplies: [tech-inner-rule]\n---\n\n# 001 - A\n\nWords.\n");
        Environment.CurrentDirectory = nested;

        var (_, output) = _docs.Run("check");

        Assert.Contains("this project has no list of principles", output);
    }
}
