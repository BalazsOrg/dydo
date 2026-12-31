namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

public sealed class DocsSafetyTests
{
    [Fact, Trait("Job", "trap: DYD-5274 index suggested all six links on the page init wrote")]
    [Feature("dydo.docs"), EndToEndTest, Trap("index suggested all six links on the page init wrote")]
    public void InitialNavigationIsComplete()
    {
        using var d = DocsCase.Initialised();
        var before = d.Read("index.md");
        var output = d.Expect(2, "index").Output;
        Assert.DoesNotContain("Suggested addition", output);
        Assert.Contains("No missing navigation links", output);
        Assert.Equal(before, d.Read("index.md"));
    }

    [Fact, Trait("Job", "trap: DYD-5274 index counted text instead of working links")]
    [Feature("dydo.docs"), EndToEndTest, Trap("index counted text instead of working links")]
    public void OnlyWorkingLinksCountTowardsNavigation()
    {
        using var d = new DocsCase();
        d.Write("glossary.md", DocsCase.Hub);
        d.Write("understand/about.md", DocsCase.Hub);
        d.Write("guides/_guides.md", DocsCase.Hub);
        d.Write("index.md", DocsCase.Hub +
            "\n[Terms](guides/../glossary.md#index) [About](./understand/about.md#absent) " +
            "[Guides](guides/_guides) `./guides/_guides.md`\n");
        var output = d.Expect(2, "index").Output;
        Assert.DoesNotContain("Glossary", output);
        Assert.Contains("./understand/about.md", output);
        Assert.Contains("./guides/_guides.md", output);
    }

    [Fact, Trait("Job", "contract: DYD-5240 docs writers stay inside the docs folder")]
    [Feature("dydo.docs"), EndToEndTest, Contract("docs writers stay inside the docs folder")]
    public void MissingExclusionsDoNotAuthorizeConfigEdits()
    {
        using var d = new DocsCase("""{"scanExclude":[]}""");
        var before = d.Snapshot();
        Assert.Contains("Ask the owner to add '_system/.local/'", d.Expect(0, "fix").Output);
        Assert.Equal(before, d.Snapshot());
    }

    [Fact, Trait("Job", "trap: DYD-5267 fix refused the project folder containing its docs")]
    [Feature("dydo.docs"), EndToEndTest, Trap("fix refused the project folder containing its docs")]
    public void ProjectScopeOnlyRepairsDocs()
    {
        using var d = new DocsCase();
        d.Write("My Page.md", DocsCase.Hub);
        var outside = d.WriteFile("Other Page.md", DocsCase.Hub);
        d.Expect(0, "fix", ".");
        Assert.True(d.Exists("my-page.md"));
        Assert.True(File.Exists(outside));
    }

    [Fact, Trait("Job", "trap: DYD-4409 a linked folder led fix out of the docs")]
    [Feature("dydo.docs"), EndToEndTest, Trap("a linked folder led fix out of the docs")]
    public void LinkedFolderIsSkipped()
    {
        if (OperatingSystem.IsWindows()) return;
        using var d = new DocsCase();
        var outside = d.WriteFile("outside/Other File.md", DocsCase.Hub);
        Directory.CreateSymbolicLink(d.Doc("shared"), d.At("outside"));
        d.Expect(0, "fix");
        Assert.True(File.Exists(outside));
    }

    [Fact, Trait("Job", "contract: DYD-5240 index cannot write outside the selected tree")]
    [Feature("dydo.docs"), EndToEndTest, Contract("index cannot write outside the selected tree")]
    public void OutsideIndexIsRefused()
    {
        using var d = new DocsCase();
        var other = d.WriteFile("outside/index.md", DocsCase.Hub);
        d.Expect(2, "index", d.At("outside"));
        Assert.Equal(DocsCase.Hub, File.ReadAllText(other));
    }

    [Fact, Trait("Job", "trap: DYD-5235 nested docs repository lost the project exclusions")]
    [Feature("dydo.docs"), EndToEndTest, Trap("nested docs repository lost the project exclusions")]
    public void ExcludedDraftInLegacyRepositoryStaysPut()
    {
        using var d = new DocsCase("""{"scanExclude":["drafts/","agents/","_system/.local/"]}""");
        Directory.Move(d.Docs, d.At("docs"));
        d.Repository("docs");
        var draft = d.WriteFile("docs/drafts/My Draft.md", DocsCase.Hub);
        d.Expect(2, "fix", draft);
        Assert.True(File.Exists(draft));
    }

    [Fact, Trait("Job", "trap: DYD-5237 subfolder docs shadowed the project")]
    [Feature("dydo.docs"), EndToEndTest, Trap("subfolder docs shadowed the project")]
    public void LegacyRootBelongsToProject()
    {
        using var d = new DocsCase("""{"scanExclude":["agents/","_system/.local/"]}""");
        Directory.Move(d.Docs, d.At("docs"));
        d.WriteFile("sub/docs/index.md", DocsCase.Hub);
        d.WriteFile("sub/docs/Other File.md", DocsCase.Hub);
        d.WriteFile("docs/My Page.md", DocsCase.Hub);
        Environment.CurrentDirectory = d.At("sub");
        d.Expect(0, "fix");
        Assert.True(File.Exists(d.At("docs/my-page.md")));
        Assert.True(File.Exists(d.At("sub/docs/Other File.md")));
    }

    [Fact, Trait("Job", "trap: DYD-4409 a named outside file was renamed")]
    [Feature("dydo.docs"), EndToEndTest, Trap("a named outside file was renamed")]
    public void OutsideFileIsRefused()
    {
        using var d = new DocsCase();
        var path = d.WriteFile("README.md", DocsCase.Hub);
        d.Expect(2, "fix", path);
        Assert.True(File.Exists(path));
    }

    [Fact, Trait("Job", "trap: DYD-4411 a rename broke inbound links outside docs")]
    [Feature("dydo.docs"), EndToEndTest, Trap("a rename broke inbound links outside docs")]
    public void LinkedFileKeepsItsName()
    {
        using var d = new DocsCase();
        d.Write("My Page.md", DocsCase.Hub);
        d.WriteFile("README.md", "[Page](./dydo/My%20Page.md#part)");
        Assert.Contains("README.md", d.Expect(1, "fix").Output);
        Assert.True(d.Exists("My Page.md"));
    }

    [Fact, Trait("Job", "trap: DYD-5238 generated navigation pointed at absent pages")]
    [Feature("dydo.docs"), EndToEndTest, Trap("generated navigation pointed at absent pages")]
    public void SmallIndexOnlyLinksExistingPages()
    {
        using var d = new DocsCase();
        File.Delete(d.Doc("index.md"));
        d.Expect(0, "index");
        d.Expect(0, "check");
    }

    [Theory, Trait("Job", "trap: DYD-5239 existing evidence failed the extension check")]
    [Feature("dydo.docs"), EndToEndTest, Trap("existing evidence failed the extension check")]
    [InlineData("notes")]
    [InlineData("run.log")]
    public void EvidenceCanHaveAnyExtension(string name)
    {
        using var d = new DocsCase();
        d.Write("index.md", DocsCase.Hub + $"\n[Log](<./{name}>)\n");
        var log = d.Write(name, "OK");
        d.Expect(0, "check");
        File.Delete(log);
        Assert.Contains("Broken link", d.Expect(1, "check").Output);
    }

    [Fact, Trait("Job", "trap: DYD-4405 graph chose a root namesake instead of the local page")]
    [Feature("dydo.docs"), EndToEndTest, Trap("graph chose a root namesake instead of the local page")]
    public void GraphUsesLocalPathFirst()
    {
        using var d = new DocsCase();
        d.Write("page.md", DocsCase.Hub);
        d.Write("guides/page.md", DocsCase.Hub);
        d.Write("guides/source.md", DocsCase.Hub + "\n[Here](./page.md)\n");
        Environment.CurrentDirectory = d.Doc("guides");
        Assert.Contains("source.md", d.Expect(0, "graph", "./page.md", "--incoming").Output);
    }

    [Fact, Trait("Job", "trap: DYD-5236 index erased authored navigation")]
    [Feature("dydo.docs"), EndToEndTest, Trap("index erased authored navigation")]
    public void AdditionsToGeneratedIndexSurvive()
    {
        using var d = new DocsCase();
        File.Delete(d.Doc("index.md"));
        d.Expect(0, "index");
        File.AppendAllText(d.Doc("index.md"), "Owner note.");
        var before = d.Snapshot();
        d.Expect(2, "index");
        Assert.Equal(before, d.Snapshot());
    }

    [Fact, Trait("Job", "trap: DYD-5266 the unchanged output of the 3.6.0 package stopped refreshing")]
    [Feature("dydo.docs"), EndToEndTest, Trap("the unchanged output of the 3.6.0 package stopped refreshing")]
    public void OnlyAnUneditedLegacyPageCanBeRenewed()
    {
        using var d = new DocsCase();
        const string legacy = """
        ---
        area: general
        type: hub
        ---

        # DynaDocs Index

        This is the entry point for AI agents and humans exploring the DynaDocs documentation.

        ## How to Navigate

        1. Start with [About This Project](./understand/about.md) if you're new
        2. Browse by purpose below
        3. Use the [Glossary](./glossary.md) for term definitions

        ## Documentation Sections

        ### Understand - What Things Are
        Core concepts, domain knowledge, architecture

        ### Guides - How to Do Things
        [Development Guides](./guides/_guides.md) - Task-oriented guides for backend, frontend, microservices

        ### Reference - Specs and Lookups
        *reference/ folder not found*

        ### Project - How We Work
        *project/ folder not found*
        """ + "\n\n";
        d.Write("project/_project.md", DocsCase.Hub);
        var edited = legacy + "Owner note.";
        d.Write("index.md", edited);
        Assert.Contains("./project/_project.md", d.Expect(2, "index").Output);
        Assert.Equal(edited, d.Read("index.md"));

        d.Write("index.md", legacy);
        d.Expect(0, "index");
        Assert.Contains("./project/_project.md", d.Read("index.md"));
    }
}
