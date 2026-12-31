namespace DynaDocs.Tests.Docs;

using System.Text;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class UndecodableDocumentTests
{
    private const string Legacy = DocsCase.Guide + "\n# Jegyzet\n\nTükörfúrógép, lásd [[target-doc]].\n";

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("dydo fix wrote a file that is not valid UTF-8 back with every byte it could not decode replaced, said Fixed and exited 0")]
    [InlineData("guides/jegyzet.md", "iso-8859-1")]
    [InlineData("guides/Jegyzet One.md", "iso-8859-1")]
    [InlineData("guides/jegyzet.md", "utf-16 cut short")]
    [Trait("Job", "trap: DYD-4413: dydo fix wrote a file that is not valid UTF-8 back with every byte it could not decode replaced, said Fixed and exited 0")]
    public void Fix_LeavesADocumentItCannotDecode_NamesIt_AndStillFixesTheOthers(string name, string encoding)
    {
        using var docs = new DocsCase();
        docs.Write("guides/target-doc.md", DocsCase.Guide + "\n# Target\n\nTarget.\n");
        docs.Write("guides/other.md", DocsCase.Guide + "\n# Other\n\nSee [[target-doc]].\n");
        docs.Write(name, "");
        byte[] own = encoding == "iso-8859-1"
            ? Encoding.Latin1.GetBytes(Legacy)
            : [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(Legacy), 0x41];
        File.WriteAllBytes(docs.Doc(name), own);

        var (_, output) = docs.Expect(1, "fix");

        Assert.True(docs.Exists(name), $"{name} was renamed:\n{output}");
        Assert.Equal(own, File.ReadAllBytes(docs.Doc(name)));
        Assert.Contains(name, output);
        Assert.Contains("Converted 1 wikilinks", output);
        Assert.Contains("[target-doc](./target-doc.md)", docs.Read("guides/other.md"));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("dydo index replaced an index.md it could not decode")]
    [Trait("Job", "trap: DYD-4413: dydo index replaced an index.md it could not decode")]
    public void Index_LeavesAnIndexItCannotDecode_AndNamesIt()
    {
        using var docs = new DocsCase();
        var own = Encoding.Latin1.GetBytes(DocsCase.Hub + "\nTükörfúrógép.\n");
        File.WriteAllBytes(docs.Doc("index.md"), own);

        var (_, output) = docs.Expect(2, "index");

        Assert.Equal(own, File.ReadAllBytes(docs.Doc("index.md")));
        Assert.Contains("index.md", output);
        Assert.DoesNotContain("Generated", output);
    }
}
