namespace DynaDocs.Tests.Docs;

public sealed class CheckCommandTests
{
    private const string Guide = DocsCase.Guide;
    private const string Body = "\n# Doc\n\nText.\n";
    private const string OffLimitsHead = "---\ntype: config\n---\n\n# Files Off-Limits\n\n";

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo check exit 0 (a project dydo init scaffolds has no errors)")]
    public void AFreshlyInitialisedProject_PassesCheck()
    {
        using var docs = DocsCase.Initialised();

        docs.Expect(0, "check");
    }

    [Theory]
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
    [Trait("Job", "contract: dydo-commands-core.md dydo check (validates dydo.json itself; config errors count toward exit 1)")]
    public void AConfigError_IsExitOne()
    {
        using var docs = new DocsCase("""{"version":1,"structure":{"root":"dydo"},"scanExclude":["agents/"]}""");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("_system/.local/", output);
    }

    [Theory]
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
    [Trait("Job", "trap: DYD-1580 an unclosed fence in the off-limits file silently dropped the patterns after it; check must fail with exit 1")]
    public void AnUnclosedFenceInTheOffLimitsFile_IsAnError()
    {
        using var docs = new DocsCase();
        docs.Write("files-off-limits.md", OffLimitsHead + "```\n.env*\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("files-off-limits.md", output);
    }

    [Fact]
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
