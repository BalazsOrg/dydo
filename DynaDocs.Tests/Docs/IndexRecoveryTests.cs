namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

public sealed class IndexRecoveryTests
{
    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("moving an undecodable index away before retrying changed which docs folder index refreshed")]
    [Trait("Job", "trap: DYD-4938 moving an undecodable index away before retrying changed which docs folder index refreshed")]
    [InlineData("dydo")]
    [InlineData("docs/my site")]
    public void Index_AdvisesRecoveryInPlace(string root)
    {
        using var docs = new DocsCase();
        File.Delete(docs.Doc("index.md"));
        docs.Expect(0, "index");
        var generated = docs.Read("index.md");
        docs.WriteFile("dydo.json", """{"version":1,"scanExclude":["_system/.local/","agents/"]}""");
        if (root != "dydo")
        {
            Directory.CreateDirectory(docs.At("docs"));
            Directory.Move(docs.Docs, docs.At(root));
        }
        else
        {
            docs.WriteFile("docs/index.md", generated);
            docs.WriteFile("docs/guides/_guides.md", DocsCase.Hub);
        }
        var index = docs.At($"{root}/index.md");
        byte[] broken = [0xff, 0x41];
        File.WriteAllBytes(index, broken);
        var before = docs.Snapshot();

        var (_, output) = docs.Expect(2, "index", docs.At(root));
        Assert.Contains("in place", output);
        Assert.DoesNotContain("move it away", output);
        Assert.Equal(before, docs.Snapshot());

        File.Copy(index, index + ".bak");
        File.WriteAllText(index, generated);
        docs.WriteFile($"{root}/reference/_reference.md", DocsCase.Hub);
        var resaved = docs.Snapshot();
        docs.Expect(0, "index", docs.At(root));
        Assert.Contains("reference/_reference.md", File.ReadAllText(index));
        foreach (var file in resaved.Where(pair => pair.Key != Path.GetRelativePath(docs.Root, index)))
            Assert.Equal(file.Value, Convert.ToBase64String(File.ReadAllBytes(docs.At(file.Key))));
        Assert.Equal(broken, File.ReadAllBytes(index + ".bak"));
    }
}
