namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using static DynaDocs.Tests.Integration.PushedRepository;

[Collection("Integration")]
[Trait("Job", "trap: DYD-1817 check, fix and graph conflated case twins and literal backslashes with separators")]
public sealed class DocumentIdentityTests : IDisposable
{
    private const string Guide = "---\narea: guides\ntype: guide\n---\n\n# Guide\n\n";
    private readonly DocsCase _project = new();

    [SkippableTheory]
    [Feature("dydo.docs"), EndToEndTest, Trap("check, fix and graph conflated case twins and literal backslashes with separators")]
    [InlineData("a", "A")]
    [InlineData(@"a\b", "a/b")]
    public void Check_RejectsLinksThatOnlyResolveInTheOtherFolder(string here, string other)
    {
        RequireDistinctFolders(here, other);
        var source = _project.Write($"guides/{here}/source.md", Guide +
            "[wrong](./other.md) [right](./here.md#local) [wrong asset](./other.png) [right asset](./here.png)\n");
        _project.Write($"guides/{here}/here.md", Guide + "## Local\n");
        _project.Write($"guides/{here}/here.png", "local");
        _project.Write($"guides/{other}/other.md", Guide);
        _project.Write($"guides/{other}/other.png", "other");

        var (code, output) = DydoCli.RunCombined("check", source);

        Assert.True(code == 1, $"exit {code}\n{output}");
        Assert.Contains("Broken link: ./other.md", output);
        Assert.Contains("Broken link: ./other.png", output);
        Assert.DoesNotContain("Broken link: ./here", output);
    }

    [SkippableTheory]
    [Feature("dydo.docs"), EndToEndTest, Trap("check, fix and graph conflated case twins and literal backslashes with separators")]
    [InlineData("from", "to", "../to/target.md")]
    [InlineData("a", "A", "../A/target.md")]
    [InlineData(@"a\b", "a/b", "../a/b/target.md")]
    [InlineData("a/b", @"a\b", "../../a%5Cb/target.md")]
    public void Fix_RewritesToTheOtherFolderAndCheckFollowsTheLink(string here, string other, string expected)
    {
        RequireDistinctFolders(here, other);
        var source = _project.Write($"guides/{here}/source.md", Guide + "[[target|Read me]] and [[local]]\n");
        _project.Write($"guides/{here}/local.md", Guide);
        var untouched = _project.Write($"guides/{other}/source.md", Guide + "[[target]]\n");
        var target = _project.Write($"guides/{other}/target.md", Guide + "Destination\n");

        var fix = DydoCli.RunCombined("fix", source);

        Assert.True(fix.Code == 0, $"exit {fix.Code}\n{fix.Output}");
        var content = File.ReadAllText(source);
        Assert.Equal(Guide + $"[Read me]({expected}) and [local](./local.md)\n", content);
        var link = Markdown.Parse(content).Descendants<LinkInline>().First();
        var destination = Uri.UnescapeDataString(Assert.IsType<string>(link.Url));
        Assert.Equal(Guide + "Destination\n", File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, destination)));
        Assert.Equal(Guide + "Destination\n", File.ReadAllText(target));
        Assert.Equal(Guide + "[[target]]\n", File.ReadAllText(untouched));

        var check = DydoCli.RunCombined("check", source);
        Assert.DoesNotContain("Broken link", check.Output);
        Assert.DoesNotContain("Wikilink found", check.Output);
        if (here.Contains('\\'))
        {
            Assert.True(check.Code == 1, $"exit {check.Code}\n{check.Output}");
            Assert.Contains(@"Folder name should be kebab-case: a\b", check.Output);
        }
        else
            Assert.True(check.Code == 0, $"exit {check.Code}\n{check.Output}");
    }

    [SkippableTheory]
    [Feature("dydo.docs"), EndToEndTest, Trap("check, fix and graph conflated case twins and literal backslashes with separators")]
    [InlineData("a", "A")]
    [InlineData(@"a\b", "a/b")]
    public void Graph_KeepsEachPagesOwnLinksAndBacklinks(string here, string other)
    {
        RequireDistinctFolders(here, other);
        _project.Write("page.md", Guide);
        _project.Write($"guides/{here}/page.md", Guide + "[one](./one.md)\n");
        _project.Write($"guides/{other}/page.md", Guide + "[two](./two.md)\n");
        _project.Write($"guides/{here}/one.md", Guide);
        _project.Write($"guides/{other}/two.md", Guide);
        _project.Write("guides/start.md", Guide + $"[second](./{other}/page.md)\n");

        var first = DydoCli.RunCombined("graph", $"guides/{here}/page.md", "--incoming");
        var second = DydoCli.RunCombined("graph", $"dydo/guides/{other}/page.md", "--incoming");
        Assert.True(first.Code == 0 && second.Code == 0, first.Output + second.Output);
        Assert.DoesNotContain("start.md:", first.Output);
        Assert.Contains("start.md:", second.Output);
        Assert.Contains("one.md", first.Output);
        Assert.DoesNotContain("two.md", first.Output);
        Assert.Contains("two.md", second.Output);
        Assert.DoesNotContain("one.md", second.Output);
        var stats = DydoCli.RunCombined("graph", "stats");
        Assert.True(stats.Code == 0, stats.Output);
        Assert.Contains($"0  guides/{here}/page.md", stats.Output);
        Assert.Contains($"1  guides/{other}/page.md", stats.Output);
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("check, fix and graph conflated case twins and literal backslashes with separators")]
    public void Fix_UsesTheExactFileNameWhenTwoNamesDifferOnlyByCase()
    {
        var source = _project.Write("source.md", Guide + "[[target]] and [[Target]]\n");
        _project.Write("guides/target.md", Guide + "Lower\n");
        Skip.If(File.Exists(_project.Doc("guides/Target.md")), "The filesystem folds case.");
        _project.Write("guides/Target.md", Guide + "Upper\n");

        var fix = DydoCli.RunCombined("fix", source);

        Assert.True(fix.Code == 0, $"exit {fix.Code}\n{fix.Output}");
        Assert.Equal(Guide + "[target](./guides/target.md) and [Target](./guides/Target.md)\n", File.ReadAllText(source));
        var check = DydoCli.RunCombined("check", source);
        Assert.True(check.Code == 0, $"exit {check.Code}\n{check.Output}");

        _project.Write("reference/target.md", Guide);
        _project.Write("source.md", Guide + "[[target]]\n");
        var ambiguous = DydoCli.RunCombined("fix", source);
        Assert.Contains("Ambiguous wikilink", ambiguous.Output);
        Assert.Equal(Guide + "[[target]]\n", File.ReadAllText(source));
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("check, fix and graph conflated case twins and literal backslashes with separators")]
    public void Check_OnlyAnEditToTheExplainingDocumentClearsItsWarning()
    {
        RequireDistinctFolders(@"a\b", "a/b");
        Git(_project.Root, "init", "-b", "fixture");
        Git(_project.Root, "config", "user.name", "Test");
        Git(_project.Root, "config", "user.email", "test@example.com");
        Git(_project.Root, "config", "commit.gpgsign", "false");
        var code = Path.Combine(_project.Root, "example.cs");
        File.WriteAllText(code, "original");
        var doc = _project.Write(@"guides/a\b/page.md", Guide.Replace("type: guide", "type: guide\nexplains: example.cs"));
        var lookalike = _project.Write("guides/a/b/page.md", Guide);
        Commit(_project.Root, "docs and code");
        File.AppendAllText(code, " changed");
        File.AppendAllText(lookalike, "changed");

        var before = DydoCli.RunCombined("check", doc, "--base", "HEAD");
        Assert.Contains(@"guides/a\b/page.md explains touched paths: example.cs", before.Output);

        File.AppendAllText(doc, "updated");
        var after = DydoCli.RunCombined("check", doc, "--base", "HEAD");
        Assert.Contains(@"Folder name should be kebab-case: a\b", after.Output);
        Assert.DoesNotContain("comparison unavailable", after.Output);
        Assert.DoesNotContain("explains touched paths", after.Output);
    }

    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("check, fix and graph conflated case twins and literal backslashes with separators")]
    public void Check_LookalikesDoNotInheritTheRealFoldersRules()
    {
        Skip.If(OperatingSystem.IsWindows(), "A backslash is a separator on Windows.");
        _project.Write(@"project\future-features/idea.md", Guide);
        _project.Write(@"understand\about.md", Guide + "[Describe the project in 2-3 sentences]");
        _project.Write(@"other\understand/about.md", Guide + "[Describe the project in 2-3 sentences]");

        var (code, output) = DydoCli.RunCombined("check");

        Assert.True(code == 1, $"exit {code}\n{output}");
        Assert.DoesNotContain("FutureFeatures require", output);
        Assert.DoesNotContain("About.md is not customized", output);
        Assert.Contains(@"Folder name should be kebab-case: project\future-features", output);
    }

    private void RequireDistinctFolders(string here, string other)
    {
        Directory.CreateDirectory(_project.Doc($"guides/{here}"));
        Skip.If(Directory.Exists(_project.Doc($"guides/{other}")), "These paths name the same folder on this volume.");
    }

    public void Dispose() => _project.Dispose();
}
