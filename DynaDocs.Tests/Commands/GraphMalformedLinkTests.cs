namespace DynaDocs.Tests.Commands;

using DynaDocs.Tests.Docs;
using Dytest.TestTags;

[Collection("Integration")]
[Trait("Job", "trap: DYD-1830 a malformed target can abort graph before the next link")]
public sealed class GraphMalformedLinkTests
{
    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a malformed target can abort graph before the next link")]
    [InlineData("[Index](../index.md)", true)]
    [InlineData("Index", false)]
    public void Graph_KeepsLaterLinksInTheSameDocument_AfterAMalformedTarget(string laterLine, bool linksToIndex)
    {
        var root = Directory.CreateTempSubdirectory("dydo-1830-").FullName;
        var docs = Path.Combine(root, "dydo");
        Directory.CreateDirectory(Path.Combine(docs, "guides"));
        File.WriteAllText(Path.Combine(root, "dydo.json"), DocsCase.Config);
        File.WriteAllText(Path.Combine(docs, "index.md"), DocsCase.Hub);
        File.WriteAllText(Path.Combine(docs, "guides", "start.md"),
            $"# Start\n\n[Broken](./miss\0ing.md)\n{laterLine}\n");

        var (code, stdout, stderr) = DydoCli.Run("graph", "index.md", "--incoming", "--degree", "0", "--root", root);

        Assert.True(code == 0, $"exit {code}, expected 0:\n{stdout}{stderr}");
        var rows = stdout.ReplaceLineEndings("\n").Split('\n');
        if (linksToIndex)
            Assert.Contains("  guides/start.md:4", rows);
        else
        {
            Assert.DoesNotContain("  guides/start.md:4", rows);
            Assert.Contains("  (none)", rows);
        }
    }
}
