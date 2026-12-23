namespace DynaDocs.Tests.Commands;

using DynaDocs.Tests.Docs;
using DynaDocs.Utils;

[Collection("Integration")]
public sealed class FixFullFoldScopeTests
{
    [SkippableFact]
    [Trait("Job", "trap: DYD-1821 single-file fix misses the selected guide when the volume accepts STRASSE for Straße")]
    public void Fix_ExplicitFile_FullFoldAliasConvertsWikilinksOnlyInTheSelectedGuide()
    {
        var root = Directory.CreateTempSubdirectory("dydo-fix-full-fold-").FullName;
        var docs = Path.Combine(root, "dydo");
        var guides = Path.Combine(docs, "guides");
        var stored = Path.Combine(guides, "Straße");
        var alternate = Path.Combine(guides, "STRASSE");
        Directory.CreateDirectory(stored);

        try
        {
            Assert.Empty(Directory.GetFileSystemEntries(alternate));
        }
        catch (DirectoryNotFoundException)
        {
            Assert.Empty(Directory.GetFileSystemEntries(stored));
            Skip.If(true, "This test volume did not resolve STRASSE to Straße. Full-fold proof is still missing.");
        }

        Assert.Equal("Straße", Path.GetFileName(Assert.Single(Directory.GetDirectories(guides))));
        Directory.CreateDirectory(Path.Combine(docs, "_system"));
        File.WriteAllText(Path.Combine(root, "dydo.json"), DocsCase.Config);
        File.WriteAllText(Path.Combine(docs, "index.md"), DocsCase.Hub);

        const string guide = "---\narea: guides\ntype: guide\n---\n\n";
        const string original = "See [[destination]].\n";
        const string corrected = "See [destination](../destination.md).\n";
        File.WriteAllText(Path.Combine(guides, "destination.md"), guide + "# Destination\n");

        var exact = Path.Combine(stored, "exact.md");
        var selected = Path.Combine(stored, "selected.md");
        var alias = Path.Combine(alternate, "selected.md");
        var sibling = Path.Combine(stored, "sibling.md");
        File.WriteAllText(exact, guide + "# Exact\n\n" + original);
        File.WriteAllText(selected, guide + "# Selected\n\n" + original);
        File.WriteAllText(sibling, guide + "# Sibling\n\n" + original);
        var siblingBytes = File.ReadAllBytes(sibling);

        Fix(exact);
        Assert.Equal(guide + "# Exact\n\n" + corrected, File.ReadAllText(exact));
        Assert.Equal(guide + "# Selected\n\n" + original, File.ReadAllText(selected));
        Assert.Equal(siblingBytes, File.ReadAllBytes(sibling));

        Assert.Equal(guide + "# Selected\n\n" + original, File.ReadAllText(alias));
        Fix(alias);
        Assert.Equal(guide + "# Selected\n\n" + corrected, File.ReadAllText(selected));
        Assert.Equal(siblingBytes, File.ReadAllBytes(sibling));

        static void Fix(string path)
        {
            var (code, output) = DydoCli.RunCombined("fix", path);
            Assert.True(code == ExitCodes.Success, $"fix {path} exited {code}, expected 0:\n{output}");
        }
    }
}
