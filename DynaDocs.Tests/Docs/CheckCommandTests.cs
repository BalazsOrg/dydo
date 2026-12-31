namespace DynaDocs.Tests.Docs;

using System.Text.RegularExpressions;
using Dytest.TestTags;

public sealed class CheckCommandTests
{
    private const string Guide = DocsCase.Guide;
    private const string Body = "\n# Doc\n\nText.\n";
    private const string OffLimitsHead = "---\ntype: config\n---\n\n# Files Off-Limits\n\n";
    private const string KnowledgeConfig =
        """{"version":1,"structure":{"root":"knowledge"},"scanExclude":["_system/.local/","agents/"]}""";
    private const string UnknownType = "---\narea: guides\ntype: runbok\n---\n" + Body;

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("check reported success outside any project, and claimed it checked documents even when none were found")]
    [Trait("Job", "trap: DYD-4368 check reported success outside any project, and claimed it checked documents even when none were found")]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void WithoutADocsFolder_CheckSaysNothingWasChecked(bool configured, int exit)
    {
        using var docs = new DocsCase("""{"version":1,"scanExclude":["_system/.local/","agents/"]}""");
        Directory.Delete(docs.Docs, recursive: true);
        if (!configured) File.Delete(docs.At("dydo.json"));

        var (_, output) = docs.Expect(exit, "check");

        Assert.Contains("No docs folder found.", output);
        Assert.DoesNotContain("All checks passed", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check exit 0 (a project dydo init scaffolds has no errors)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check exit 0 (a project dydo init scaffolds has no errors)")]
    public void AFreshlyInitialisedProject_PassesCheck()
    {
        using var docs = DocsCase.Initialised();

        docs.Expect(0, "check");
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check <path> (absolute or cwd-relative; links resolve against the whole tree, findings come only from the path; outside the docs tree or missing is exit 2)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check <path> (absolute or cwd-relative; links resolve against the whole tree, findings come only from the path; outside the docs tree or missing is exit 2)")]
    [InlineData("dydo/guides", 1, "./missing.md", "gone.md")]
    [InlineData("{root}/dydo/guides", 1, "./missing.md", "gone.md")]
    [InlineData("dydo/guides/source.md", 1, "./missing.md", "gone.md")]
    [InlineData("dydo/reference/target.md", 0, null, "missing.md")]
    [InlineData("dydo", 1, "gone.md", null)]
    [InlineData("dydo/nowhere", 2, "nowhere", null)]
    [InlineData("outside", 2, "outside", null)]
    [InlineData(".", 1, "gone.md", null)]
    public void APath_ScopesTheFindings(string path, int exit, string? shown, string? hidden)
    {
        using var docs = new DocsCase();
        docs.Write("guides/source.md", Guide + Body + "\n[Reference](../reference/target.md)\n[Missing](./missing.md)\n");
        docs.Write("reference/target.md", "---\narea: reference\ntype: reference\n---\n\n# Target\n");
        docs.Write("reference/broken.md", "---\narea: reference\ntype: reference\n---\n\n# Broken\n\n[Gone](./gone.md)\n");
        Directory.CreateDirectory(docs.At("outside"));
        var argument = path.Replace("{root}", docs.Root).Replace("{scratch}", docs.Scratch);

        var (_, output) = docs.Expect(exit, "check", argument);

        if (shown is not null) Assert.Contains(shown, output);
        if (hidden is not null) Assert.DoesNotContain(hidden, output);
        Assert.DoesNotContain("target.md:", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check <path> (a link from inside the path to a doc outside it resolves against the whole tree)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check <path> (a link from inside the path to a doc outside it resolves against the whole tree)")]
    public void AScopedLink_ResolvesOutsideTheScope()
    {
        using var docs = new DocsCase();
        docs.Write("guides/source.md", Guide + Body + "\n[Reference](../reference/target.md#part)\n");
        docs.Write("reference/target.md", "---\narea: reference\ntype: reference\n---\n\n# Target\n\n## Part\n");

        var (_, output) = docs.Expect(0, "check", "dydo/guides");

        Assert.DoesNotContain("target.md", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check --root (the project containing <dir> or a file in it; a --root in no dydo project is exit 2; <path> stays cwd-relative)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check --root (the project containing <dir> or a file in it; a --root in no dydo project is exit 2; <path> stays cwd-relative)")]
    [InlineData(1, "gone.md", "--root", "{other}")]
    [InlineData(1, "gone.md", "--root", "{other}/dydo/guides")]
    [InlineData(1, "gone.md", "--root", "{other}/dydo/index.md")]
    [InlineData(2, "dydo", "--root", "{nowhere}")]
    [InlineData(2, "dydo", "--root", "{missing}")]
    [InlineData(1, "gone.md", "--root", "{other}", "{other}/dydo/guides")]
    [InlineData(2, "outside", "--root", "{other}", "dydo/guides")]
    [InlineData(0, null)]
    public void TheRootOption_ChecksTheProjectContainingIt(int exit, string? shown, params string[] args)
    {
        using var docs = new DocsCase();
        docs.Write("guides/setup.md", Guide + Body);
        var other = Path.Combine(docs.Scratch, "other");
        Directory.CreateDirectory(Path.Combine(other, "dydo", "guides"));
        File.WriteAllText(Path.Combine(other, "dydo.json"), DocsCase.Config);
        File.WriteAllText(Path.Combine(other, "dydo", "index.md"), DocsCase.Hub);
        File.WriteAllText(Path.Combine(other, "dydo", "files-off-limits.md"), DocsCase.OffLimits);
        File.WriteAllText(Path.Combine(other, "dydo", "guides", "broken.md"), Guide + Body + "\n[Gone](./gone.md)\n");
        Directory.CreateDirectory(Path.Combine(docs.Scratch, "nowhere"));
        var expanded = args.Select(arg => arg
            .Replace("{other}", other)
            .Replace("{nowhere}", Path.Combine(docs.Scratch, "nowhere"))
            .Replace("{missing}", Path.Combine(docs.Scratch, "missing"))).ToArray();

        var (_, output) = docs.Expect(exit, ["check", .. expanded]);

        if (shown is not null) Assert.Contains(shown, output, StringComparison.OrdinalIgnoreCase);
        else Assert.DoesNotContain("gone.md", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("the heading of the errors went to stderr and their files and lines to stdout, so a saved report had them apart")]
    [Trait("Job", "trap: DYD-5068 the heading of the errors went to stderr and their files and lines to stdout, so a saved report had them apart")]
    public void AReportOnStdout_HasEachHeadingAboveItsFilesAndLines()
    {
        using var docs = new DocsCase();
        docs.Write("guides/a.md", Guide + "\n# A\n\n[gone](./gone-a.md)\n");
        docs.Write("guides/b.md", Guide + "\n# B\n\n[gone](./gone-b.md)\n");

        var (code, stdout, stderr) = DydoCli.Run("check");

        Assert.Equal((1, ""), (code, stderr));
        var lines = stdout.Split('\n').Select(line => line.Trim()).ToList();
        int At(string text) => lines.FindIndex(line => line.Contains(text, StringComparison.Ordinal));
        int[] order = [At("ERRORS:"), At("guides/a.md"), At("gone-a.md"), At("guides/b.md"), At("gone-b.md"), At("Found 2 errors"), At("Found errors.")];
        Assert.DoesNotContain(-1, order);
        Assert.Equal(order.Order(), order);
    }

    private static string[] Check(string? path) => path is null ? ["check"] : ["check", path];

    private static void MoveToKnowledge(DocsCase docs, bool legacy)
    {
        Directory.Move(docs.Docs, docs.At("knowledge"));
        docs.WriteFile("knowledge/guides/a.md", UnknownType);
        if (legacy) docs.WriteFile("docs/index.md", DocsCase.Hub);
    }

    private static bool NamesRootIndex(string output) => Regex.IsMatch(output.Replace('\\', '/'),
        @"(?:(?<![\w.-])knowledge/|(?<![\w./-]))index\.md(?![\w/-]|\.\w)");

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a configured root without index.md was skipped, so check passed on no docs or a legacy docs/, or called the configured folder outside the docs tree")]
    [Trait("Job", "trap: DYD-5061 a configured root without index.md was skipped, so check passed on no docs or a legacy docs/, or called the configured folder outside the docs tree")]
    [InlineData(false, null)]
    [InlineData(false, "knowledge/guides")]
    [InlineData(true, null)]
    [InlineData(true, "knowledge/guides")]
    public void AConfiguredRootWithoutAnIndex_IsCheckedOrDiagnosed(bool legacy, string? path)
    {
        using var docs = new DocsCase(KnowledgeConfig);
        MoveToKnowledge(docs, legacy);
        File.Delete(docs.At("knowledge/index.md"));

        var (code, output) = docs.Run(Check(path));

        Assert.DoesNotContain("outside the docs tree", output, StringComparison.OrdinalIgnoreCase);
        Assert.True(code != 0 && (output.Contains("runbok") || NamesRootIndex(output)),
            $"exit {code}: neither the bad type nor the root's missing index was reported\n{output}");
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a configured root that did not exist was forgotten, so check passed on nothing or on an unrelated docs")]
    [Trait("Job", "trap: DYD-5108 a configured root that did not exist was forgotten, so check passed on nothing or on an unrelated docs/")]
    [InlineData(false, false, null)]
    [InlineData(true, false, null)]
    [InlineData(true, false, "docs")]
    [InlineData(true, false, "knowledge/guides")]
    [InlineData(false, true, null)]
    [InlineData(true, true, null)]
    public void AConfiguredRootThatIsNotThere_IsNamed_AndNothingElseIsChecked(bool legacy, bool inGit, string? path)
    {
        using var docs = new DocsCase(KnowledgeConfig);
        Directory.Delete(docs.Docs, recursive: true);
        if (legacy) docs.WriteFile("docs/index.md", UnknownType);
        if (inGit) docs.Git("init", "-q");

        var (_, output) = docs.Expect(1, Check(path));

        Assert.Contains("There is no folder knowledge/, so no document was checked", output);
        Assert.DoesNotContain("runbok", output);
        Assert.DoesNotContain("All checks passed", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Edge("a dydo.json that names no root, in a project without dydo/, keeps the legacy discovery and gets no new error")]
    [Trait("Job", "edge: DYD-5108 a dydo.json that names no root, in a project without dydo/, keeps the legacy discovery and gets no new error")]
    [InlineData("")]
    [InlineData("\"structure\":{},")]
    [InlineData("\"structure\":{\"root\":\"\"},")]
    public void WithoutANamedRoot_TheLegacyDocsFolderIsChecked(string structure)
    {
        using var docs = new DocsCase($$"""{"version":1,{{structure}}"scanExclude":["_system/.local/","agents/"]}""");
        Directory.Delete(docs.Docs, recursive: true);
        docs.Expect(0, "check");

        docs.WriteFile("docs/index.md", UnknownType);
        Assert.Contains("runbok", docs.Expect(1, "check").Output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("configuration.md structure.root (an indexed root is the docs tree, with or without a legacy docs/ beside it)")]
    [Trait("Job", "contract: configuration.md structure.root (an indexed root is the docs tree, with or without a legacy docs/ beside it)")]
    [InlineData(false, null)]
    [InlineData(false, "knowledge/guides")]
    [InlineData(true, null)]
    [InlineData(true, "knowledge/guides")]
    public void AnIndexedConfiguredRoot_FailsOnlyWhileItsDocIsBad(bool legacy, string? path)
    {
        using var docs = new DocsCase(KnowledgeConfig);
        MoveToKnowledge(docs, legacy);

        var (_, output) = docs.Expect(1, Check(path));
        Assert.Contains("runbok", output);

        docs.WriteFile("knowledge/guides/a.md", Guide + Body);
        docs.Expect(0, Check(path));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("with no dydo.json at or above the project, check still discovers a legacy docs")]
    [Trait("Job", "contract: DYD-5061 with no dydo.json at or above the project, check still discovers a legacy docs/")]
    [InlineData(null)]
    [InlineData("docs/guides")]
    public void WithoutAConfig_TheLegacyDocsFolderIsChecked(string? path)
    {
        using var docs = new DocsCase();
        Directory.Move(docs.Docs, docs.At("docs"));
        File.Delete(docs.At("dydo.json"));
        docs.WriteFile("docs/guides/a.md", UnknownType);

        var (_, output) = docs.Expect(1, Check(path));
        Assert.Contains("runbok", output);

        docs.WriteFile("docs/guides/a.md", Guide + Body);
        docs.Expect(0, Check(path));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check (validates dydo.json itself; config errors count toward exit 1)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check (validates dydo.json itself; config errors count toward exit 1)")]
    public void AConfigError_IsExitOne()
    {
        using var docs = new DocsCase("""{"version":1,"structure":{"root":"dydo"},"scanExclude":["agents/"]}""");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("_system/.local/", output);
        Assert.Contains("Found 1 error", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("files-off-limits.md and dydo-commands-core.md dydo check (validates the off-limits file; literal paths must exist; a finding there is a warning)")]
    [Trait("Job", "contract: files-off-limits.md and dydo-commands-core.md dydo check (validates the off-limits file; literal paths must exist; a finding there is a warning)")]
    [InlineData(OffLimitsHead + "```\n.env*\n```\n", null)]
    [InlineData(OffLimitsHead + "```\n.env*\nconfig/missing.json\n```\n", "config/missing.json")]
    [InlineData(OffLimitsHead + "```\n.env*\n.env*\n```\n", ".env*")]
    [InlineData(null, "files-off-limits.md")]
    public void TheOffLimitsFile_IsValidated(string? offLimits, string? shown)
    {
        using var docs = new DocsCase();
        if (offLimits is null) File.Delete(docs.Doc("files-off-limits.md"));
        else docs.Write("files-off-limits.md", offLimits);

        var (_, output) = docs.Expect(0, "check");

        if (shown is null) Assert.DoesNotContain("files-off-limits.md", output);
        else Assert.Contains(shown, output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("an unclosed fence in the off-limits file silently dropped the patterns after it; check must fail with exit 1")]
    [Trait("Job", "trap: DYD-1580 an unclosed fence in the off-limits file silently dropped the patterns after it; check must fail with exit 1")]
    public void AnUnclosedFenceInTheOffLimitsFile_IsAnError()
    {
        using var docs = new DocsCase();
        docs.Write("files-off-limits.md", OffLimitsHead + "```\n.env*\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("files-off-limits.md", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check <path> (findings come only from the path, so the off-limits file at the root is not reported)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check <path> (findings come only from the path, so the off-limits file at the root is not reported)")]
    public void AScopedCheck_DoesNotReportTheOffLimitsFile()
    {
        using var docs = new DocsCase();
        File.Delete(docs.Doc("files-off-limits.md"));
        docs.Write("guides/doc.md", Guide + Body);

        var (_, output) = docs.Expect(0, "check", "dydo/guides");

        Assert.DoesNotContain("files-off-limits.md", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("configuration.md scanExclude (a listed folder is not documentation; _system/.local/ and agents/ are excluded even when the config drops them)")]
    [Trait("Job", "contract: configuration.md scanExclude (a listed folder is not documentation; _system/.local/ and agents/ are excluded even when the config drops them)")]
    [InlineData(DocsCase.Config, "agents/workspace/Scratch Notes.md", 0, null)]
    [InlineData(DocsCase.Config, "_system/.local/worktrees/foo/Bar.md", 0, null)]
    [InlineData("""{"version":1,"structure":{"root":"dydo"},"scanExclude":["agents/"]}""", "_system/.local/worktrees/foo/Bar.md", 1, "_system/.local/")]
    [InlineData("""{"version":1,"structure":{"root":"dydo"},"scanExclude":["_system/.local/"]}""", "agents/workspace/Scratch Notes.md", 1, "agents/")]
    [InlineData("""{"version":1,"structure":{"root":"dydo"},"scanExclude":["_system/.local/","agents/","drafts/"]}""", "drafts/Bad Name.md", 0, null)]
    public void AnExcludedFolder_IsNotDocumentation(string config, string path, int exit, string? configError)
    {
        using var docs = new DocsCase(config);
        docs.Write(path, "[Missing](./missing.md)\n");

        var (_, output) = docs.Expect(exit, "check");

        Assert.DoesNotContain("missing.md", output);
        Assert.DoesNotContain(Path.GetFileName(path), output);
        if (configError is not null) Assert.Contains(configError, output);
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("on a case-sensitive filesystem a scope naming dydo/guides also checked its case twin dydo/Guides")]
    [Trait("Job", "trap: DYD-1744 on a case-sensitive filesystem a scope naming dydo/guides also checked its case twin dydo/Guides")]
    public void AScope_SkipsItsCaseTwin()
    {
        using var docs = new DocsCase();
        docs.Write("guides/doc.md", Guide + Body);
        Directory.CreateDirectory(docs.Doc("Guides"));
        Skip.If(Directory.GetDirectories(docs.Docs, "?uides").Length < 2, "The filesystem folds case.");
        docs.Write("Guides/twin.md", Guide + Body + "\n[Missing](./missing.md)\n");

        var (_, output) = docs.Expect(0, "check", "dydo/guides");

        Assert.DoesNotContain("missing.md", output);
    }

    [SkippableFact]
    [Feature("dydo.casefold"), EndToEndTest, Trap("on a case-folding volume a scope spelled in another case named no folder")]
    [Trait("Job", "trap: DYD-1810 on a case-folding volume a scope spelled in another case named no folder")]
    public void AScopeSpelledInAnotherCase_ChecksTheStoredFolder()
    {
        using var docs = new DocsCase();
        docs.Write("guides/linked.md", Guide + Body + "\n[Missing](./missing.md)\n");
        Skip.IfNot(Directory.Exists(docs.Doc("GUIDES")), "The filesystem keeps case.");

        var (_, output) = docs.Expect(1, "check", "dydo/GUIDES");

        Assert.Contains("./missing.md", output);
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("off Windows a scope under a folder whose name holds a backslash selected none of its docs")]
    [Trait("Job", "trap: DYD-1810 off Windows a scope under a folder whose name holds a backslash selected none of its docs")]
    public void AScopeWithABackslashInItsName_ChecksItsDocs()
    {
        Skip.If(OperatingSystem.IsWindows(), "A backslash is a separator on Windows.");
        using var docs = new DocsCase();
        docs.Write("guides/back\\slash/inside.md", Guide + Body + "\n[Missing](./missing.md)\n");

        var (_, output) = docs.Expect(1, "check", "dydo/guides/back\\slash");

        Assert.Contains("./missing.md", output);
    }
}
