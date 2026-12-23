namespace DynaDocs.Tests.Commands;

using DynaDocs.Tests.Docs;

internal sealed record FullFoldProject(string Root, string Guides, string Stored, string Alternate)
{
    public static FullFoldProject CreateOrSkip()
    {
        var root = Directory.CreateTempSubdirectory("dydo-full-fold-").FullName;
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
        return new FullFoldProject(root, guides, stored, alternate);
    }
}
