namespace DynaDocs.Tests.Docs;

using System.Text;
using Dytest.TestTags;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

[Collection("Integration")]
public sealed class CombinedDocumentIdentityTests
{
    private const string Config = """
        {"version":1,"structure":{"root":"dydo"},
         "scanExclude":["_system/.local/","agents/","Guides/","notes/a/b/"]}
        """;
    private const string Guide = "---\narea: guides\ntype: guide\n---\n\n# Guide\n\n";

    [SkippableTheory]
    [Feature("dydo.docs"), EndToEndTest, Trap("an excluded lookalike can hide the eligible link target or steal its graph edge")]
    [Trait("Job", "trap: DYD-1817 an excluded lookalike can hide the eligible link target or steal its graph edge")]
    [InlineData("Guides", "guides", "./guides/target.md")]
    [InlineData("notes/a/b", @"notes/a\b", "./notes/a%5Cb/target.md")]
    [InlineData("agents", "Agents", "./Agents/target.md")]
    [InlineData("agents/workspace", @"agents\workspace", "./agents%5Cworkspace/target.md")]
    public void Fix_LinksOnlyToTheEligibleSibling(string excluded, string eligible, string expected)
    {
        using var project = new DocsCase(Config);
        var excludedPath = $"{excluded}/target.md";
        var eligiblePath = $"{eligible}/target.md";
        var excludedFile = project.Write(excludedPath, Guide + "## Here\n\n[[start]]\n");
        Skip.If(Directory.Exists(project.Doc(eligible)), "Both spellings name the same folder on this volume.");

        var target = project.Write(eligiblePath, Guide + "## Here\n\nEligible.\n");
        var source = project.Write("start.md", Guide + "[[target#here|Read]]\n");
        var probe = project.Write("probe.md", Guide + $"[excluded](./{excludedPath})\n");
        var excludedBytes = File.ReadAllBytes(excludedFile);
        var targetBytes = File.ReadAllBytes(target);
        var probeBytes = File.ReadAllBytes(probe);
        var expectedSource = Encoding.UTF8.GetBytes(Guide + $"[Read]({expected}#here)\n");

        Assert.Contains("Wikilink found: [[target#here|Read]]", Run(1, "check", source));
        Assert.Contains($"Broken link: ./{excludedPath}", Run(1, "check", probe));
        Assert.Contains("Converted 1 wikilinks to relative paths", Run(0, "fix", project.Docs));

        var link = Assert.Single(Markdown.Parse(File.ReadAllText(source)).Descendants<LinkInline>());
        Assert.False(link.IsImage);
        var url = Assert.IsType<string>(link.Url);
        Assert.Equal(expected + "#here", url);
        Assert.Equal(target, Path.GetFullPath(Uri.UnescapeDataString(url.Split('#')[0]), project.Docs));

        AssertResult();
        Assert.Contains("Fixed 0 issues automatically.", Run(0, "fix", project.Docs));
        AssertResult();

        void AssertResult()
        {
            Assert.Equal(expectedSource, File.ReadAllBytes(source));
            Assert.Equal(excludedBytes, File.ReadAllBytes(excludedFile));
            Assert.Equal(targetBytes, File.ReadAllBytes(target));
            Assert.Equal(probeBytes, File.ReadAllBytes(probe));
            Assert.Contains("Found 0 errors, 0 warnings in 1 files.", Run(0, "check", source));
            Assert.Contains($"Broken link: ./{excludedPath}", Run(1, "check", probe));

            var outgoing = Run(0, "graph", "start.md");
            Assert.Contains($"[degree 1] {eligiblePath}", outgoing.Split('\n', StringSplitOptions.TrimEntries));
            var incoming = Run(0, "graph", eligiblePath, "--incoming");
            Assert.Contains("start.md:8", incoming.Split('\n', StringSplitOptions.TrimEntries));
            Assert.Contains("no outgoing links", Run(0, "graph", "probe.md"));
            Assert.Contains($"File not found: {excludedPath}", Run(2, "graph", excludedPath));
            var stats = Run(0, "graph", "stats");
            Assert.Contains(", 1 internal links", stats);
            Assert.DoesNotContain(excludedPath, stats);
        }
    }

    private static string Run(int expectedCode, params string[] args)
    {
        var (code, output) = DydoCli.RunCombined(args);
        Assert.True(code == expectedCode, $"{string.Join(' ', args)} exited {code}, expected {expectedCode}\n{output}");
        return output;
    }
}
