namespace DynaDocs.Tests.Integration;

using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Utils;

[Collection("Integration")]
[Trait("Job", "trap: DYD-134 (a failed or no-op dydo fix keeps dydo.json bytes); contract: dydo-commands-core.md dydo fix")]
public class FixCommandIntegrationTests : IntegrationTestBase
{
    [Fact]
    public async Task Fix_ValidationErrorsPreserveOriginalConfigBytes()
    {
        (await InitProjectAsync()).AssertSuccess();
        var configPath = Path.Combine(TestDir, "dydo.json");
        RemoveScanExcludeInvariant(configPath);
        AddLegacyModels(configPath);
        var original = File.ReadAllBytes(configPath);
        WriteFile("dydo/guides/Bad Name.md", "---\narea: guides\ntype: guide\n---\n\n# Bad Name\n");
        WriteFile("dydo/guides/bad-name.md", "---\narea: guides\ntype: guide\n---\n\n# Existing\n");

        var (exitCode, stdout, _) = ConsoleCapture.All(() => FixCommand.Execute(DydoDir));

        Assert.Equal(ExitCodes.ValidationErrors, exitCode);
        Assert.Contains("issues require manual attention", stdout);
        Assert.Equal(original, File.ReadAllBytes(configPath));
        Assert.Contains("\"models\"", File.ReadAllText(configPath));
        Assert.Empty(Directory.GetFiles(TestDir, "dydo.json.*.tmp"));
    }

    [Fact]
    public async Task Fix_PostWorkFailure_PreservesOriginalConfigBytes()
    {
        (await InitProjectAsync()).AssertSuccess();
        var configPath = Path.Combine(TestDir, "dydo.json");
        RemoveScanExcludeInvariant(configPath);
        AddLegacyModels(configPath);
        var original = File.ReadAllBytes(configPath);

        var (exitCode, stdout, stderr) = ConsoleCapture.All(() =>
            FixCommand.Execute(DydoDir, () => throw new IOException("injected post-work failure")));

        Assert.Equal(ExitCodes.ToolError, exitCode);
        Assert.Contains("injected post-work failure", stderr);
        // The in-memory restoration and the final report both precede the commit seam.
        Assert.Contains("Restored 1 scanExclude invariant(s)", stdout);
        Assert.Contains("Fixed 1 issues automatically.", stdout);
        Assert.Equal(original, File.ReadAllBytes(configPath));
        Assert.Contains("\"models\"", File.ReadAllText(configPath));
        Assert.Empty(Directory.GetFiles(TestDir, "dydo.json.*.tmp"));
    }

    [Fact]
    public async Task Fix_NoConfigChange_LeavesConfigBytesUntouched()
    {
        (await InitProjectAsync()).AssertSuccess();
        var configPath = Path.Combine(TestDir, "dydo.json");
        AddLegacyModels(configPath);
        var original = File.ReadAllBytes(configPath);

        var (exitCode, stdout, _) = ConsoleCapture.All(() => FixCommand.Execute(DydoDir));

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("Fixed 0 issues", stdout);
        Assert.Equal(original, File.ReadAllBytes(configPath));
        Assert.Contains("\"models\"", File.ReadAllText(configPath));
        Assert.Empty(Directory.GetFiles(TestDir, "dydo.json.*.tmp"));
    }

    [Fact]
    public async Task Fix_StaleAuditScanExcludeEntry_IsKeptAlongsideRestoredInvariants()
    {
        (await InitProjectAsync()).AssertSuccess();
        var configPath = Path.Combine(TestDir, "dydo.json");
        var config = new ConfigService().LoadConfigStrict(TestDir)!;
        config.ScanExclude.Remove("_system/.local/");
        config.ScanExclude.Add("_system/audit/");
        new ConfigService().SaveConfig(config, configPath);

        var (exitCode, stdout, _) = ConsoleCapture.All(() => FixCommand.Execute(DydoDir));

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("Restored 1 scanExclude invariant(s)", stdout);
        var fixedEntries = new ConfigService().LoadConfigStrict(TestDir)!.ScanExclude;
        Assert.Contains("_system/audit/", fixedEntries);
        Assert.Contains("_system/.local/", fixedEntries);
    }

    [Fact]
    public async Task Fix_ConfigWithoutAuditScanExcludeEntry_DoesNotAddOne()
    {
        (await InitProjectAsync()).AssertSuccess();
        var configPath = Path.Combine(TestDir, "dydo.json");
        RemoveScanExcludeInvariant(configPath);

        var (exitCode, _, _) = ConsoleCapture.All(() => FixCommand.Execute(DydoDir));

        Assert.Equal(ExitCodes.Success, exitCode);
        var fixedEntries = new ConfigService().LoadConfigStrict(TestDir)!.ScanExclude;
        Assert.Contains("_system/.local/", fixedEntries);
        Assert.DoesNotContain("_system/audit/", fixedEntries);
    }

    // drafts/ is excluded from scanning, and its badly named file is the user's to keep. A
    // dydo.json fix cannot parse must stop fix, naming dydo.json, under either root: read as
    // absent, it dropped the exclusion and renamed the file, or found no docs folder at all.
    [Theory]
    [Trait("Job", "trap: DYD-1743 a malformed dydo.json read as absent made dydo fix drop the project's scanExclude, or miss a custom root")]
    [InlineData("dydo")]
    [InlineData("docs")]
    public async Task Fix_MalformedConfig_StopsNamingItAndChangesNothing(string root)
    {
        (await InitProjectAsync()).AssertSuccess();
        var config = System.Text.Json.Nodes.JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["structure"]!["root"] = root;
        config["scanExclude"]!.AsArray().Add("drafts/");
        if (root != "dydo") Directory.Move(DydoDir, Path.Combine(TestDir, root));
        WriteFile($"{root}/drafts/Bad Name.md", "# Draft\n");
        WriteFile("dydo.json", config.ToJsonString().TrimEnd()[..^1]);

        var (exitCode, _, stderr) = ConsoleCapture.All(() => FixCommand.Execute(null));

        Assert.True(File.Exists(Path.Combine(TestDir, root, "drafts", "Bad Name.md")), "fix renamed an excluded file");
        Assert.Equal(ExitCodes.ToolError, exitCode);
        Assert.Contains("dydo.json has Invalid JSON", stderr);
    }

    // A root naming dydo/index.md instead of its folder: discovery found no folder there and fell
    // back to a legacy docs/ folder, so fix worked on a corpus dydo.json does not name.
    [Fact]
    [Trait("Job", "trap: DYD-1743 a structure.root running through a file sent docs discovery to the legacy fallback instead of naming dydo.json")]
    public async Task Fix_RootThroughAFile_StopsNamingTheConfig()
    {
        (await InitProjectAsync()).AssertSuccess();
        Directory.Move(DydoDir, Path.Combine(TestDir, "docs"));
        var config = System.Text.Json.Nodes.JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["structure"]!["root"] = "docs/index.md";
        WriteFile("dydo.json", config.ToJsonString());

        var (exitCode, _, stderr) = ConsoleCapture.All(() => FixCommand.Execute(null));

        Assert.Equal(ExitCodes.ToolError, exitCode);
        Assert.Contains("dydo.json structure.root runs through a file", stderr);
    }

    // The same root through index's own folder argument, which skips docs discovery: the config
    // load itself must reject the root, or index rewrites the file the root names.
    [Fact]
    [Trait("Job", "trap: DYD-1743 dydo index <path> loaded a structure.root running through a file and rewrote that file")]
    public async Task Index_WithAFolder_RootThroughAFile_StopsNamingTheConfig()
    {
        (await InitProjectAsync()).AssertSuccess();
        Directory.Move(DydoDir, Path.Combine(TestDir, "docs"));
        var config = System.Text.Json.Nodes.JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["structure"]!["root"] = "docs/index.md";
        WriteFile("dydo.json", config.ToJsonString());
        var index = ReadFile("docs/index.md");

        var result = await RunAsync(IndexCommand.Create(), "docs");

        Assert.Equal(index, ReadFile("docs/index.md"));
        Assert.True(result.ExitCode == ExitCodes.ToolError, $"exit {result.ExitCode}: {result.Stdout}");
        Assert.Contains("dydo.json structure.root runs through a file", result.Stderr);
    }

    private void RemoveScanExcludeInvariant(string configPath)
    {
        var config = new ConfigService().LoadConfigStrict(TestDir)!;
        config.ScanExclude.Remove("_system/.local/");
        new ConfigService().SaveConfig(config, configPath);
    }

    private static void AddLegacyModels(string configPath)
    {
        var raw = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
        raw["models"] = System.Text.Json.Nodes.JsonNode.Parse(
            """{"agents":{"reviewer":"strong"},"tiers":{"anthropic":{"strong":"legacy"}}}""");
        raw["unrelated"] = System.Text.Json.Nodes.JsonNode.Parse("""{"sentinel":[3,1,4]}""");
        File.WriteAllText(configPath, raw.ToJsonString());
    }

    #region Explicit File Scope

    [Fact]
    public async Task Fix_ExplicitStandaloneFile_Succeeds()
    {
        var filePath = Path.Combine(TestDir, "standalone.md");
        File.WriteAllText(filePath, "---\narea: test\ntype: context\n---\n\n# Standalone\n\nA standalone document.");

        var result = await RunAsync(FixCommand.Create(), filePath);

        result.AssertSuccess();
        Assert.Contains($"Fixing {filePath}...", result.Stdout);
        Assert.Contains("Fixed 0 issues automatically.", result.Stdout);
        Assert.DoesNotContain("Error:", result.Stderr);
    }

    [Fact]
    public async Task Fix_ExplicitFile_OnlyFixesSelectedFileAfterRename()
    {
        (await InitProjectAsync()).AssertSuccess();
        var selectedPath = Path.Combine(DydoDir, "guides", "Selected File.md");
        var unrelatedPath = Path.Combine(DydoDir, "guides", "Unrelated File.md");
        var targetPath = Path.Combine(DydoDir, "reference", "resolution-target.md");
        var content = "---\narea: guides\ntype: guide\n---\n\n# Selected\n\nSee [[resolution-target]].";
        WriteFile("dydo/guides/Selected File.md", content);
        WriteFile("dydo/guides/Unrelated File.md", content);
        WriteFile("dydo/reference/resolution-target.md", "---\narea: reference\ntype: context\n---\n\n# Resolution Target\n\nTarget document.");
        var unrelatedBefore = File.ReadAllText(unrelatedPath);
        var targetBefore = File.ReadAllText(targetPath);

        var result = await RunAsync(FixCommand.Create(), selectedPath);

        result.AssertSuccess();
        AssertFileExists("dydo/guides/selected-file.md");
        AssertFileNotExists("dydo/guides/Selected File.md");
        var selected = ReadFile("dydo/guides/selected-file.md");
        Assert.Contains("[resolution-target](../reference/resolution-target.md)", selected);
        Assert.DoesNotContain("[[resolution-target]]", selected);
        Assert.Equal(unrelatedBefore, File.ReadAllText(unrelatedPath));
        Assert.Equal(targetBefore, File.ReadAllText(targetPath));
        Assert.True(File.Exists(unrelatedPath));
        Assert.False(File.Exists(Path.Combine(DydoDir, "guides", "unrelated-file.md")));
        Assert.Contains("Renamed Selected File.md -> selected-file.md", result.Stdout);
        Assert.DoesNotContain("Unrelated File.md", result.Stdout);
        Assert.Equal(1, result.Stdout.Split("Converted 1 wikilinks to relative paths").Length - 1);
    }

    [Fact]
    public async Task Fix_ExplicitFileBesideProjectConfig_UsesParentCorpus()
    {
        (await InitProjectAsync()).AssertSuccess();
        var notePath = Path.Combine(TestDir, "Project Note.md");
        File.WriteAllText(notePath, "---\narea: test\ntype: context\n---\n\n# Project Note\n\nA project-level note.");

        var result = await RunAsync(FixCommand.Create(), notePath);

        result.AssertSuccess();
        AssertFileExists("project-note.md");
        AssertFileNotExists("Project Note.md");
        Assert.Contains("Renamed Project Note.md -> project-note.md", result.Stdout);
        Assert.DoesNotContain("Fixed 0 issues automatically.", result.Stdout);
    }

    [Fact]
    public async Task Fix_ExplicitFileInLegacyDocs_UsesContainingRoot()
    {
        WriteFile("docs/index.md", "---\narea: docs\ntype: hub\n---\n\n# Docs\n\nDocumentation root.");
        var selectedPath = Path.Combine(TestDir, "docs", "guides", "Legacy Selected.md");
        var targetPath = Path.Combine(TestDir, "docs", "reference", "legacy-target.md");
        WriteFile("docs/guides/Legacy Selected.md", "---\narea: guides\ntype: guide\n---\n\n# Legacy Selected\n\nSee [[legacy-target]].");
        WriteFile("docs/reference/legacy-target.md", "---\narea: reference\ntype: context\n---\n\n# Legacy Target\n\nTarget document.");
        var targetBefore = File.ReadAllText(targetPath);

        var result = await RunAsync(FixCommand.Create(), selectedPath);

        result.AssertSuccess();
        AssertFileExists("docs/guides/legacy-selected.md");
        AssertFileNotExists("docs/guides/Legacy Selected.md");
        var selected = ReadFile("docs/guides/legacy-selected.md");
        Assert.Contains("[legacy-target](../reference/legacy-target.md)", selected);
        Assert.DoesNotContain("[[legacy-target]]", selected);
        Assert.Equal(1, result.Stdout.Split("Converted 1 wikilinks to relative paths").Length - 1);
        Assert.Equal(targetBefore, File.ReadAllText(targetPath));
    }

    #endregion

    #region Explicit Directory Scope

    [Fact]
    public async Task Fix_ExplicitDirectory_ResolvesSiblingLinksWithoutChangingOutsideDocs()
    {
        (await InitProjectAsync()).AssertSuccess();
        var selectedDirectory = Path.Combine(DydoDir, "guides");
        var outsidePath = Path.Combine(DydoDir, "reference", "Outside File.md");
        WriteFile("dydo/guides/Selected File.md", "---\narea: guides\ntype: guide\n---\n\n# Selected\n\nSee [[resolution-target]].");
        WriteFile("dydo/reference/resolution-target.md", "---\narea: reference\ntype: context\n---\n\n# Resolution Target\n");
        WriteFile("dydo/reference/Outside File.md", "---\narea: reference\ntype: context\n---\n\n# Outside\n\nSee [[resolution-target]].");
        var outsideBefore = File.ReadAllBytes(outsidePath);

        var result = await RunAsync(FixCommand.Create(), selectedDirectory);

        result.AssertSuccess();
        AssertFileExists("dydo/guides/selected-file.md");
        AssertFileNotExists("dydo/guides/Selected File.md");
        Assert.Contains("[resolution-target](../reference/resolution-target.md)", ReadFile("dydo/guides/selected-file.md"));
        Assert.Equal(outsideBefore, File.ReadAllBytes(outsidePath));
        AssertFileNotExists("dydo/reference/outside-file.md");
        Assert.DoesNotContain("Outside File.md", result.Stdout);
    }

    [Fact]
    public async Task Fix_ExplicitDirectory_HonorsRootRelativeScanExclude()
    {
        (await InitProjectAsync()).AssertSuccess();
        var selectedDirectory = Path.Combine(DydoDir, "guides");
        var config = new ConfigService().LoadConfigStrict(TestDir)!;
        config.ScanExclude.Add("guides/excluded/");
        new ConfigService().SaveConfig(config, Path.Combine(TestDir, "dydo.json"));
        var excludedPath = Path.Combine(DydoDir, "guides", "excluded", "Excluded File.md");
        WriteFile("dydo/guides/excluded/Excluded File.md", "---\narea: guides\ntype: guide\n---\n\n# Excluded\n");
        var excludedBefore = File.ReadAllBytes(excludedPath);

        var result = await RunAsync(FixCommand.Create(), selectedDirectory);

        result.AssertSuccess();
        Assert.Equal(excludedBefore, File.ReadAllBytes(excludedPath));
        AssertFileNotExists("dydo/guides/excluded/excluded-file.md");
    }

    [Fact]
    public async Task Fix_ExplicitDirectoryOutsideDocsTree_ReturnsToolError()
    {
        (await InitProjectAsync()).AssertSuccess();
        var outsideDirectory = Path.Combine(TestDir, "outside");
        Directory.CreateDirectory(outsideDirectory);

        var result = await RunAsync(FixCommand.Create(), outsideDirectory);

        result.AssertExitCode(ExitCodes.ToolError);
        Assert.Contains($"Path is outside the docs tree: {outsideDirectory}", result.Stderr);
    }

    #endregion

    #region Case-Distinct Folders

    // DYD-1744: on a case-sensitive filesystem, dydo/guides and dydo/Guides are two folders,
    // and a scope naming one must leave the other alone.

    [SkippableFact]
    public async Task Check_ExplicitDirectory_SkipsItsCaseTwin()
    {
        (await InitProjectAsync()).AssertSuccess();
        RequireCaseTwinFolder();
        WriteFile("dydo/Guides/twin.md", "---\narea: guides\ntype: guide\n---\n\n# Twin\n\nSee [missing](./missing.md).\n");

        var result = await CheckAsync(Path.Combine(DydoDir, "guides"));

        result.AssertSuccess();
        Assert.DoesNotContain("Guides", result.Stdout);
        Assert.DoesNotContain("missing.md", result.Stdout);
    }

    [SkippableFact]
    public async Task Fix_ExplicitDirectory_LeavesItsCaseTwinUntouched()
    {
        (await InitProjectAsync()).AssertSuccess();
        RequireCaseTwinFolder();
        WriteFile("dydo/Guides/Twin File.md", "---\narea: guides\ntype: guide\n---\n\n# Twin\n");

        var result = await RunAsync(FixCommand.Create(), Path.Combine(DydoDir, "guides"));

        result.AssertSuccess();
        AssertFileExists("dydo/Guides/Twin File.md");
        AssertFileNotExists("dydo/Guides/twin-file.md");
        Assert.DoesNotContain("Twin File.md", result.Stdout);
    }

    [SkippableFact]
    public async Task Fix_ExplicitFile_SelectsItOverItsCaseTwin()
    {
        (await InitProjectAsync()).AssertSuccess();
        RequireCaseTwinFolder();
        var content = "---\narea: guides\ntype: guide\n---\n\n# Same Name\n";
        WriteFile("dydo/guides/same-name.md", content);
        WriteFile("dydo/Guides/same-name.md", content);

        var result = await RunAsync(FixCommand.Create(), Path.Combine(DydoDir, "guides", "same-name.md"));

        result.AssertSuccess();
        Assert.Contains("Fixed 0 issues automatically.", result.Stdout);
    }

    // DYD-1810: on a case-folding volume (macOS by default, Windows), a scope spelled
    // differently from the stored folder still names that folder.
    [SkippableFact]
    public async Task Check_ExplicitDirectory_SpelledInAnotherCase_ChecksTheStoredFolder()
    {
        (await InitProjectAsync()).AssertSuccess();
        Skip.IfNot(Directory.Exists(Path.Combine(DydoDir, "GUIDES")),
            "The filesystem keeps case, so another spelling names no folder.");
        WriteFile("dydo/guides/linked.md", "---\narea: guides\ntype: guide\n---\n\n# Linked\n\nSee [missing](./missing.md).\n");

        var result = await CheckAsync(Path.Combine(DydoDir, "GUIDES"));

        result.AssertExitCode(ExitCodes.ValidationErrors);
        Assert.Contains("missing.md", result.Stdout);
    }

    [SkippableFact]
    public async Task Fix_ExplicitFile_SpelledInAnotherCase_SelectsTheStoredFile()
    {
        (await InitProjectAsync()).AssertSuccess();
        WriteFile("dydo/guides/stored.md", "---\narea: guides\ntype: guide\n---\n\n# Stored\n");
        var otherSpelling = Path.Combine(DydoDir, "GUIDES", "STORED.md");
        Skip.IfNot(File.Exists(otherSpelling), "The filesystem keeps case, so another spelling names no file.");

        var result = await RunAsync(FixCommand.Create(), otherSpelling);

        result.AssertSuccess();
        Assert.Contains("Fixed 0 issues automatically.", result.Stdout);
    }

    // DYD-1810: a literal backslash is an ordinary name character on Linux, and a scope
    // under such a folder still selects the docs inside it.
    [SkippableFact]
    public async Task Check_ExplicitDirectory_WithABackslashInItsName_ChecksItsDocs()
    {
        Skip.If(OperatingSystem.IsWindows(), "A backslash is a separator on Windows.");
        (await InitProjectAsync()).AssertSuccess();
        WriteFile("dydo/guides/back\\slash/inside.md", "---\narea: guides\ntype: guide\n---\n\n# Inside\n\nSee [missing](./missing.md).\n");

        var result = await CheckAsync(Path.Combine(DydoDir, "guides", "back\\slash"));

        result.AssertExitCode(ExitCodes.ValidationErrors);
        Assert.Contains("in 1 files", result.Stdout);
    }

    // DYD-1813: a folder named a\b and the nested folder a/b are two places on Linux; fix on
    // one must rename only its own file.
    [SkippableFact]
    public async Task Fix_ExplicitDirectory_WithABackslashInItsName_LeavesTheNestedLookalikeAlone()
    {
        Skip.If(OperatingSystem.IsWindows(), "A backslash is a separator on Windows.");
        (await InitProjectAsync()).AssertSuccess();
        var content = "---\narea: guides\ntype: guide\n---\n\n# Leaf\n";
        WriteFile("dydo/guides/a\\b/Leaf File.md", content);
        WriteFile("dydo/guides/a/b/Leaf File.md", content);

        var result = await RunAsync(FixCommand.Create(), Path.Combine(DydoDir, "guides", "a\\b"));

        result.AssertSuccess();
        AssertFileExists("dydo/guides/a\\b/leaf-file.md");
        AssertFileExists("dydo/guides/a/b/Leaf File.md");
        AssertFileNotExists("dydo/guides/a/b/leaf-file.md");
    }

    private void RequireCaseTwinFolder()
    {
        Directory.CreateDirectory(Path.Combine(DydoDir, "Guides"));
        Skip.If(Directory.GetDirectories(DydoDir, "?uides").Length < 2,
            "The filesystem folds case, so case-twin folders cannot exist.");
    }

    #endregion

    #region Obsidian Compatibility

    [Fact]
    public async Task Fix_IgnoresObsidianFolder()
    {
        var initResult = await InitProjectAsync();
        initResult.AssertSuccess();

        WriteFile("dydo/.obsidian/app.json", "{\"alwaysUpdateLinks\": true}");
        WriteFile("dydo/.obsidian/appearance.json", "{\"theme\": \"obsidian\"}");
        WriteFile("dydo/.obsidian/workspace.json", "{\"main\": {}}");

        var fixCommand = FixCommand.Create();
        var fixResult = await RunAsync(fixCommand, DydoDir);

        fixResult.AssertSuccess();
        Assert.DoesNotContain(".obsidian", fixResult.Stdout);
        AssertFileNotExists("dydo/.obsidian/_index.md");
    }

    [Fact]
    public async Task Check_IgnoresObsidianFolder()
    {
        var initResult = await InitProjectAsync();
        initResult.AssertSuccess();

        WriteFile("dydo/.obsidian/app.json", "{\"alwaysUpdateLinks\": true}");
        WriteFile("dydo/.obsidian/appearance.json", "{\"theme\": \"obsidian\"}");
        WriteFile("dydo/.obsidian/workspace.json", "{\"main\": {}}");

        var fixCommand = FixCommand.Create();
        await RunAsync(fixCommand, DydoDir);

        var checkResult = await CheckAsync(DydoDir);

        checkResult.AssertSuccess();
        Assert.DoesNotContain(".obsidian", checkResult.Stdout);
    }

    #endregion

    [Fact]
    public async Task Fix_PreservesHandwrittenNavigationFiles()
    {
        (await InitProjectAsync()).AssertSuccess();
        const string hub = "# Custom hub\n";
        const string meta = "---\narea: guides\ntype: folder-meta\n---\n\n# Custom\n";
        WriteFile("dydo/guides/custom/_index.md", hub);
        WriteFile("dydo/guides/custom/_custom.md", meta);
        WriteFile("dydo/guides/custom/note.md", "---\narea: guides\ntype: guide\n---\n\n# Note\n");

        (await RunAsync(FixCommand.Create(), DydoDir)).AssertSuccess();

        Assert.Equal(hub, ReadFile("dydo/guides/custom/_index.md"));
        Assert.Equal(meta, ReadFile("dydo/guides/custom/_custom.md"));
        AssertFileExists("dydo/guides/custom/note.md");
    }

}
