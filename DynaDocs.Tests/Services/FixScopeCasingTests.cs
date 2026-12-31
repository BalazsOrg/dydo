namespace DynaDocs.Tests.Services;

using DynaDocs.Tests.Docs;
using DynaDocs.Utils;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class FixScopeCasingTests
{
    [Fact]
    [Feature("dydo.docs"), IntegrationTest(typeof(PathContainment)), Trap("single-file fix rejected a final-sigma alias")]
    [Trait("Job", "trap: DYD-1825 single-file fix rejected a final-sigma alias")]
    public void FileScope_FinalSigmaSelectsTheStoredDocument()
    {
        using var project = new DocsCase();
        var stored = project.Write("guides/σ/source.md", "# Source");
        var requested = project.Doc("guides/ς/source.md");

        Assert.True(PathContainment.ScopeSame(stored, requested),
            $"Expected {requested} to select {stored}, but it was excluded.");
    }

    [Fact]
    [Feature("dydo.docs"), IntegrationTest(typeof(PathContainment)), Trap("single-file fix admitted the Kelvin sign alongside kit.md")]
    [Trait("Job", "trap: DYD-1825 single-file fix admitted the Kelvin sign alongside kit.md")]
    public void FileScope_UppercaseKitSelectsOnlyTheAsciiFile()
    {
        using var project = new DocsCase();
        var ascii = project.Write("kit.md", "# Kit");
        var kelvin = project.Write("Kit.md", "# Kelvin");
        var requested = project.Doc("KIT.md");

        Assert.True(PathContainment.ScopeSame(ascii, requested), "KIT.md excluded kit.md.");
        Assert.False(PathContainment.ScopeSame(kelvin, requested), "KIT.md also selected Kit.md.");
    }

    [Theory]
    [Feature("dydo.docs"), IntegrationTest(typeof(PathContainment)), Trap("applying single-file casing changes directory and corpus membership")]
    [Trait("Job", "trap: DYD-1828 applying single-file casing changes directory and corpus membership")]
    [InlineData("σ", "ς", false)]
    [InlineData("Kit", "KIT", true)]
    public void DirectoryAndCorpusScopes_RetainTheirOwnCasingRule(string stored, string requested, bool expected)
    {
        using var project = new DocsCase();
        var scannedFile = project.Write($"{stored}/source.md", "# Source");
        var requestedFile = project.Doc($"{requested}/source.md");

        var inDirectory = PathContainment.ScopeWithin(scannedFile, project.Doc(requested));
        var inCorpus = PathContainment.ScopeWithin(requestedFile, project.Doc(stored));

        Assert.Equal((expected, expected), (inDirectory, inCorpus));
    }
}
