namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class FixScopeRescanTests
{
    [SkippableFact]
    [Feature("dydo.docs"), EndToEndTest, Trap("a pre-rename listing makes fix select both the renamed file and its case twin")]
    [Trait("Job", "trap: DYD-3032 a pre-rename listing makes fix select both the renamed file and its case twin")]
    public void Fix_ExplicitFile_ConvertsOnlyTheRenamedFileWhenBothNamesHaveCaseTwins()
    {
        using var project = new DocsCase();
        const string guide = "---\narea: guides\ntype: guide\n---\n\n";
        var selected = project.Write("guides/Selected File.md", guide + "# Selected\n\nSee [[resolution-target]].\n");
        var destinationTwin = project.Write("guides/Selected-File.md", guide + "# Destination twin\n\n[[resolution-target]]\n");
        var destination = project.Doc("guides/selected-file.md");
        Skip.If(File.Exists(project.Doc("guides/selected file.md")) || File.Exists(destination),
            "The original and renamed files must each be distinct from their alternate-case spelling.");

        var originalTwin = project.Write("guides/selected file.md", guide + "# Original twin\n\n[[resolution-target]]\n");
        var target = project.Write("reference/resolution-target.md", "# Resolution target\n");
        var originalTwinBytes = File.ReadAllBytes(originalTwin);
        var destinationTwinBytes = File.ReadAllBytes(destinationTwin);
        var targetBytes = File.ReadAllBytes(target);
        AssertGuideNames(selected);

        var (code, output) = DydoCli.RunCombined("fix", selected);

        Assert.True(code == 0, $"exit {code}, expected 0:\n{output}");
        AssertGuideNames(destination);
        Assert.Equal(guide + "# Selected\n\nSee [resolution-target](../reference/resolution-target.md).\n",
            File.ReadAllText(destination));
        var conversion = Assert.Single(output.Split('\n'), line => line.Contains("wikilinks to relative paths", StringComparison.Ordinal));
        Assert.Contains("Converted 1 wikilinks to relative paths", conversion);
        Assert.Equal(originalTwinBytes, File.ReadAllBytes(originalTwin));
        Assert.Equal(destinationTwinBytes, File.ReadAllBytes(destinationTwin));
        Assert.Equal(targetBytes, File.ReadAllBytes(target));

        void AssertGuideNames(string selectedPath) =>
            Assert.Equal(new[] { selectedPath, originalTwin, destinationTwin }.Order(StringComparer.Ordinal),
                Directory.GetFiles(project.Doc("guides")).Order(StringComparer.Ordinal));
    }
}
