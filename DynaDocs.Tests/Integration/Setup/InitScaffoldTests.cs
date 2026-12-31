namespace DynaDocs.Tests.Integration.Setup;

using System.Text.RegularExpressions;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class InitScaffoldTests : SetupCaseBase
{
    private static readonly string[] GitignoreRows = ["dydo/agents/", "dydo/_system/.local/", "/.claude/skills/", "/.agents/skills/"];

    public static TheoryData<string> ScaffoldFiles()
    {
        var root = Path.Combine(RepositoryRoot(), "Scaffold", "dydo");
        var data = new TheoryData<string>();
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            data.Add(Path.GetRelativePath(root, file).Replace('\\', '/'));
        return data;
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: every mode writes dydo.json, the tree, AGENTS.md (never CLAUDE.md) and the four .gitignore rows")]
    [InlineData("none")]
    [InlineData("claude")]
    [InlineData("codex")]
    [InlineData("all")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: every mode writes dydo.json, the tree, AGENTS.md (never CLAUDE.md) and the four .gitignore rows")]
    public async Task EveryMode_WritesTheTreeTheEntryPointAndTheGitignoreRows(string integration)
    {
        await InitAsync(integration);

        foreach (var file in new[] { "dydo.json", "AGENTS.md", "dydo/files-off-limits.md", "dydo/_system/types.json", "dydo/index.md" })
            AssertFileExists(file);
        AssertFileNotExists("CLAUDE.md");
        var gitignore = ReadFile(".gitignore").ReplaceLineEndings("\n").Split('\n');
        foreach (var row in GitignoreRows)
            Assert.Contains(row, gitignore);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: none stops at the tree, with no runtime integration")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: none stops at the tree, with no runtime integration")]
    public async Task None_WiresNoRuntime()
    {
        await InitAsync("none");

        Assert.False(Exists(".claude"), ".claude/ was written by init none");
        Assert.False(Exists(".codex"), ".codex/ was written by init none");
        var integrations = Json("dydo.json")["integrations"];
        foreach (var host in new[] { "claude", "codex" })
            Assert.True((bool?)integrations?[host] != true, $"init none recorded integrations.{host}: {integrations?.ToJsonString()}");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("scaffold-and-customization.md Framework documents: Scaffold/dydo/** is copied verbatim under its final name")]
    [MemberData(nameof(ScaffoldFiles))]
    [Trait("Job", "contract: scaffold-and-customization.md Framework documents: Scaffold/dydo/** is copied verbatim under its final name")]
    public async Task EachFrameworkDocument_IsTheScaffoldFileVerbatim(string file)
    {
        await InitAsync("none");

        var expected = File.ReadAllText(Path.Combine(RepositoryRoot(), "Scaffold", "dydo", file)).ReplaceLineEndings("\n");
        AssertFileExists($"dydo/{file}");
        Assert.Equal(expected, ReadFile($"dydo/{file}").ReplaceLineEndings("\n"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("scaffold-and-customization.md: Scaffold/entry-point.md becomes AGENTS.md with {{PROJECT_NAME}} substituted, and no placeholder is left anywhere")]
    [Trait("Job", "contract: scaffold-and-customization.md: Scaffold/entry-point.md becomes AGENTS.md with {{PROJECT_NAME}} substituted, and no placeholder is left anywhere")]
    public async Task EntryPoint_IsTheTemplateWithTheProjectName()
    {
        await InitAsync("none");

        var template = File.ReadAllText(Path.Combine(RepositoryRoot(), "Scaffold", "entry-point.md")).ReplaceLineEndings("\n");
        Assert.Equal(template.Replace("{{PROJECT_NAME}}", ProjectName).TrimEnd('\n'), ReadFile("AGENTS.md").ReplaceLineEndings("\n").TrimEnd('\n'));
        var placeholders = Snapshot().Where(f => Regex.IsMatch(System.Text.Encoding.UTF8.GetString(f.Value), @"\{\{[A-Z_]+\}\}")).Select(f => f.Key).ToList();
        Assert.True(placeholders.Count == 0, $"Placeholders left in: {string.Join(", ", placeholders)}");
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("configuration.md dydoVersion: a fresh init records the running release; dydo.json carries structure.root and no retired field")]
    [Trait("Job", "contract: configuration.md dydoVersion: a fresh init records the running release; dydo.json carries structure.root and no retired field")]
    public async Task FreshInit_RecordsTheRunningRelease_AndNoRetiredField()
    {
        var version = await RunningVersionAsync();

        await InitAsync("none");

        var config = Json("dydo.json");
        Assert.Equal(version, (string?)config["dydoVersion"]);
        Assert.Equal("dydo", (string?)config["structure"]?["root"]);
        foreach (var retired in new[] { "skills", "frameworkHashes" })
            Assert.Null(config[retired]);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo init: an existing documentation or entry-point file is left as it is")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init: an existing documentation or entry-point file is left as it is")]
    public async Task ExistingDocumentsAndEntryPoint_AreLeftAsTheyAre()
    {
        WriteText("AGENTS.md", "# Our own entry point\n");
        WriteText("dydo/index.md", "# Our own index\n");
        WriteText("dydo/guides/testing-strategy.md", "# Our own strategy\n");

        await InitAsync("none");

        Assert.Equal("# Our own entry point\n", ReadFile("AGENTS.md"));
        Assert.Equal("# Our own index\n", ReadFile("dydo/index.md"));
        Assert.Equal("# Our own strategy\n", ReadFile("dydo/guides/testing-strategy.md"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("init claimed it linked an existing AGENTS.md to the documentation")]
    [Trait("Job", "trap: DYD-4361: init claimed it linked an existing AGENTS.md to the documentation")]
    public async Task AnExistingEntryPoint_GetsLinkInstructions()
    {
        const string Original = "# Our instructions\r\nUse tabs.\r\n";
        WriteText("AGENTS.md", Original);

        var result = await InitAsync("all");

        Assert.Equal(Original, ReadFile("AGENTS.md"));
        Assert.DoesNotContain("Documentation funnel created", result.Stdout);
        Assert.Contains(result.Stdout.Split('\n'), line => line.Contains("AGENTS.md") &&
            line.Contains("link", StringComparison.OrdinalIgnoreCase) && line.Contains("dydo/index.md"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("scaffold-and-customization.md: init never compares _system/types.json with its own; the project's types stay")]
    [Trait("Job", "contract: scaffold-and-customization.md: init never compares _system/types.json with its own; the project's types stay")]
    public async Task TypesFile_KeepsTheProjectsOwnTypes()
    {
        WriteText("dydo/_system/types.json", "[\n  \"hub\",\n  \"our-own-type\"\n]\n");

        await InitAsync("none");

        Assert.Contains("\"our-own-type\"", ReadFile("dydo/_system/types.json"));
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("getting-started.md step 2: an existing tree, with dydo.json at its root, is not re-initialized")]
    [Trait("Job", "contract: getting-started.md step 2: an existing tree, with dydo.json at its root, is not re-initialized")]
    public async Task ExistingProject_IsNotReinitialized()
    {
        await InitAsync("none");
        WriteText("dydo/index.md", "# Edited in place\n");
        File.Delete(PathOf("dydo/welcome.md"));
        var before = Snapshot();

        var result = await DydoAsync("init", "claude");

        Assert.NotEqual(0, result.ExitCode);
        AssertUnchanged(before, result);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("the scanExclude invariant: a fresh init passes dydo check, and agent scratch under dydo/agents/ stays out of it")]
    [InlineData(null)]
    [InlineData("dydo/agents/sample/bad-doc.md")]
    [Trait("Job", "trap: the scanExclude invariant: a fresh init passes dydo check, and agent scratch under dydo/agents/ stays out of it")]
    public async Task FreshInit_PassesCheck_WithAgentScratchExcluded(string? scratch)
    {
        await InitAsync("none");
        if (scratch != null) WriteText(scratch, "no frontmatter at all, [broken](./nowhere.md)");

        var check = await DydoAsync("check");

        Assert.True(check.ExitCode == 0, $"exit {check.ExitCode}, expected 0\n{check.Stdout}{check.Stderr}");
        Assert.DoesNotContain("bad-doc.md", check.Stdout + check.Stderr);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("getting-started.md step 6: dydo check warns about the uncustomized foundation documents until the project fills them in")]
    [Trait("Job", "contract: getting-started.md step 6 and DYD-99: dydo check warns about the uncustomized foundation documents until the project fills them in")]
    public async Task CustomizingTheFoundationDocuments_ClearsTheirWarnings()
    {
        await InitAsync("none");
        var fresh = await DydoAsync("check");
        Assert.Contains("about.md", fresh.Stdout + fresh.Stderr);

        WriteText("dydo/understand/about.md", """
            ---
            area: understand
            type: context
            ---

            # About This Project

            Pocket Tasks is a small command-line task list for one person's daily work.
            It adds a task, lists open tasks and marks a task complete in a local JSON file.

            ---

            *See [architecture.md](./architecture.md) for technical structure.*
            """);
        WriteText("dydo/understand/architecture.md", """
            ---
            area: understand
            type: concept
            ---

            # Architecture Overview

            Pocket Tasks is a Python command-line application with a task service and a local JSON store.

            ## Key Components

            - Commands turn add, list and complete requests into task-service calls.
            - The JSON store loads and saves task records at the path the command layer gives it.

            ## Related

            - [About](./about.md) - What the project is for
            """);

        var customized = await DydoAsync("check");

        Assert.True(customized.ExitCode == 0, $"exit {customized.ExitCode}\n{customized.Stdout}{customized.Stderr}");
        Assert.DoesNotContain("about.md", customized.Stdout + customized.Stderr);
        Assert.DoesNotContain("architecture.md", customized.Stdout + customized.Stderr);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("DR 073 §4: dydo's product law reaches a project as a reference doc, written from the dydo-principles skill, that nothing points at")]
    [Trait("Job", "contract: DR 073 §4: dydo's product law reaches a project as a reference doc, written from the dydo-principles skill, that nothing points at")]
    public async Task PrinciplesReference_CarriesTheSkillsLaw_AndNothingPointsAtIt()
    {
        await InitAsync("none");

        var reference = ReadFile("dydo/reference/dydo-principles.md");
        var skill = Path.Combine(RepositoryRoot(), "skills", "engineering", "dydo-principles");
        var principles = Directory.EnumerateFiles(Path.Combine(skill, "resources"), "*.md").Select(Path.GetFileNameWithoutExtension).ToList();
        Assert.NotEmpty(principles);
        var missing = principles.Where(slug => !reference.Contains(slug!)).ToList();
        Assert.True(missing.Count == 0, $"Principles of the skill missing from the reference copy: {string.Join(", ", missing)}");
        var axioms = Regex.Matches(File.ReadAllText(Path.Combine(RepositoryRoot(), "dydo", "law", "dydo", "axioms.md")), @"^#{2,3} (dydo-[a-z-]+)", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(axioms);
        Assert.All(axioms, axiom => Assert.Contains(axiom, reference));

        var pointers = Snapshot().Where(f => f.Key != "dydo/reference/dydo-principles.md"
            && System.Text.Encoding.UTF8.GetString(f.Value).Contains("dydo-principles.md")).Select(f => f.Key).ToList();
        Assert.True(pointers.Count == 0, $"Scaffolded files pointing at the principles reference: {string.Join(", ", pointers)}");
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Trap("an init that stopped partway had already written dydo.json, so the rerun was refused and --join left the docs missing")]
    [InlineData("claude")]
    [InlineData("all")]
    [Trait("Job", "trap: DYD-4360, an init that stopped partway had already written dydo.json, so the rerun was refused and --join left the docs missing")]
    public async Task AnInitThatStoppedPartway_IsFinishedByTheRerun(string integration)
    {
        await InitAsync(integration);
        var whole = Snapshot();
        foreach (var entry in new DirectoryInfo(TestDir).EnumerateFileSystemInfos())
            if (entry is DirectoryInfo folder) folder.Delete(recursive: true); else entry.Delete();
        WriteText("dydo", "a file where the docs folder goes");

        var stopped = await DydoAsync("init", integration);

        Assert.NotEqual(0, stopped.ExitCode);
        Assert.False(Exists("dydo.json"), $"init stopped, yet dydo.json says the project is set up:\n{stopped.Stdout}");
        File.Delete(PathOf("dydo"));
        AssertUnchanged(whole, await InitAsync(integration));
    }
}
