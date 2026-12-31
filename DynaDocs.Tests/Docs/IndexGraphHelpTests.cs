namespace DynaDocs.Tests.Docs;

using System.Text.RegularExpressions;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

public sealed partial class IndexGraphHelpTests
{
    private const string Guide = DocsCase.Guide;

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("writing-docs.md (navigation pages are optional authored pages, so index links none that does not exist)")]
    [Trait("Job", "contract: writing-docs.md (navigation pages are optional authored pages, so index links none that does not exist)")]
    public void Index_LinksNoMissingNavigationPage()
    {
        using var docs = DocsCase.Initialised();
        File.Delete(docs.Doc("index.md"));
        docs.Expect(0, "index");
        File.Delete(docs.Doc("guides/_guides.md"));

        docs.Expect(0, "index");

        Assert.DoesNotContain("_guides.md", docs.Read("index.md"));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo graph <file> (outgoing links; --incoming; --degree; no external pages)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo graph <file> (outgoing links; --incoming; --degree; no external pages)")]
    [InlineData("guides/a.md", "guides/b.md", "guides/deep/c.md")]
    [InlineData("guides/a.md --degree 2", "guides/deep/c.md", "example.com")]
    [InlineData("guides/b.md --incoming", "guides/a.md", "guides/deep/c.md")]
    [InlineData("guides/b.md --incoming", "guides/d.md", "example.com")]
    [InlineData("guides/deep/c.md", "c.md", "guides/b.md")]
    public void Graph_ShowsTheLinkedDocuments(string args, string shown, string hidden)
    {
        using var docs = Linked();

        var (_, output) = docs.Expect(0, ["graph", .. args.Split(' ')]);

        Assert.Contains(shown, output);
        Assert.DoesNotContain(hidden, output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-utilities.md Exit Codes 2 (dydo graph on an unknown file, and dydo graph stats or dydo index with no dydo project, are tool errors that write nothing)")]
    [Trait("Job", "contract: dydo-commands-utilities.md Exit Codes 2 (dydo graph on an unknown file, and dydo graph stats or dydo index with no dydo project, are tool errors that write nothing)")]
    [InlineData(true, "graph", "guides/missing.md")]
    [InlineData(false, "graph", "stats")]
    [InlineData(false, "index")]
    public void Graph_WithNothingToRead_IsExitTwo(bool project, params string[] args)
    {
        if (project)
        {
            using var docs = Linked();
            docs.Expect(2, args);
            return;
        }
        var folder = FixtureRoot.CreateFolder("dydo-docs-none-");
        var original = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = folder;
            var (code, stdout, stderr) = DydoCli.Run(args);
            Assert.True(code == 2, $"exit {code}\n{stdout}{stderr}");
            Assert.Empty(Directory.GetFileSystemEntries(folder));
        }
        finally
        {
            Environment.CurrentDirectory = original;
            DynaDocs.Services.LinkSafeDelete.DeleteTree(folder);
        }
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo graph stats (repository-wide statistics; --top ranks at most that many documents; --root reads another project)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo graph stats (repository-wide statistics; --top ranks at most that many documents; --root reads another project)")]
    public void GraphStats_RanksTheMostLinkedDocuments()
    {
        using var docs = Linked();
        var elsewhere = Path.Combine(docs.Scratch, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        Environment.CurrentDirectory = elsewhere;

        var (_, all) = docs.Expect(0, "graph", "stats", "--root", docs.Root);
        var (_, top) = docs.Expect(0, "graph", "stats", "--top", "1", "--root", docs.Root);

        Assert.Contains("guides/b.md", all);
        Assert.DoesNotContain("example.com", all);
        Assert.Single(RankedRow().Matches(top));
        Assert.Contains("guides/b.md", RankedRow().Match(top).Value);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo graph <file> --root (the project containing <dir> or a file in it, read from outside any project)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo graph <file> --root (the project containing <dir> or a file in it, read from outside any project)")]
    [InlineData("{root}")]
    [InlineData("{root}/dydo/guides")]
    [InlineData("{root}/dydo/guides/a.md")]
    public void Graph_WithARoot_ReadsThatProject(string root)
    {
        using var docs = Linked();
        var elsewhere = Path.Combine(docs.Scratch, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        Environment.CurrentDirectory = elsewhere;

        var (_, output) = docs.Expect(0, "graph", "guides/b.md", "--incoming", "--root", root.Replace("{root}", docs.Root));

        Assert.Contains("guides/a.md", output);
        Assert.Contains("guides/d.md", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("check and graph resolved the same relative link to different documents")]
    [Trait("Job", "trap: #0187 check and graph resolved the same relative link to different documents")]
    [InlineData("a/source.md", "./sibling.md", "a/sibling.md")]
    [InlineData("a/source.md", "./_index.md", "a/_index.md")]
    [InlineData("a/b/source.md", "../parent.md", "a/parent.md")]
    [InlineData("a/b/source.md", "../../other.md", "other.md")]
    [InlineData("a/b/c/source.md", "../../foo/bar.md#part", "a/foo/bar.md")]
    [InlineData("source.md", "./top.md", "top.md")]
    public void CheckAndGraph_ResolveALinkToTheSameDocument(string source, string link, string target)
    {
        using var docs = new DocsCase();
        docs.Write("guides/" + target, Guide + "\n# Target\n\n## Part\n\nText.\n");
        docs.Write("guides/" + source, Guide + $"\n# Source\n\n[Target]({link})\n");

        docs.Expect(0, "check");
        var (_, output) = docs.Expect(0, "graph", "guides/" + target, "--incoming");

        Assert.Contains("guides/" + source, output);
    }

    [Fact]
    [Feature("dydo.cli"), EndToEndTest, Contract("dydo-commands-utilities.md dydo help and dydo-commands.md (help lists every command the reference documents)")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo help and dydo-commands.md (help lists every command the reference documents)")]
    public void Help_ListsEveryDocumentedCommand()
    {
        string[] documented =
        [
            "init", "adopt", "check", "fix", "index", "graph", "guard", "guard lift", "map", "survey", "mode", "archive",
            "clean", "pr-ready", "token-limit", "merge", "validate", "code-check", "test", "statechart", "usage", "completions", "version", "help",
        ];

        var (code, stdout, _) = DydoCli.Run("help");

        Assert.Equal(0, code);
        var listed = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimStart() + " ")
            .ToArray();
        Assert.All(documented, name => Assert.Contains(listed, line => line.StartsWith(name + " ", StringComparison.Ordinal)));
    }

    [Theory]
    [Feature("dydo.cli"), EndToEndTest, Trap("help offered statechart doctor on hosts where it can only refuse")]
    [InlineData("help")]
    [InlineData("statechart --help")]
    [Trait("Job", "trap: DYD-4541 help offered statechart doctor on hosts where it can only refuse")]
    public void Help_LabelsStatechartDoctorAsWindowsOnly(string command)
    {
        var (code, stdout, _) = DydoCli.Run(command.Split(' '));

        Assert.Equal(0, code);
        Assert.Matches(@"\bdoctor\s+\(Windows only\)", stdout);
    }

    private static DocsCase Linked()
    {
        var docs = new DocsCase();
        try
        {
            docs.Write("guides/a.md", Guide + "\n# A\n\n[B](./b.md) [Ext](https://example.com/page)\n");
            docs.Write("guides/b.md", Guide + "\n# B\n\n[C](./deep/c.md) [A](./a.md)\n");
            docs.Write("guides/deep/c.md", Guide + "\n# C\n\nNo links.\n");
            docs.Write("guides/d.md", Guide + "\n# D\n\n[B](./b.md)\n");
            return docs;
        }
        catch
        {
            docs.Dispose();
            throw;
        }
    }

    [GeneratedRegex(@"^\s+\d+\s+\d+\s+\S+\.md\s*$", RegexOptions.Multiline)]
    private static partial Regex RankedRow();
}
