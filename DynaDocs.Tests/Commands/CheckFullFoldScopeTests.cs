namespace DynaDocs.Tests.Commands;

using DynaDocs.Utils;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class CheckFullFoldScopeTests
{
    [SkippableFact]
    [Feature("dydo.casefold"), EndToEndTest, Trap("check drops a directory when the volume accepts STRASSE for Straße")]
    [Trait("Job", "trap: DYD-1821 check drops a directory when the volume accepts STRASSE for Straße")]
    public void Check_ExplicitDirectory_FullFoldAliasSelectsOnlyTheStoredGuide()
    {
        var (root, guides, stored, alternate) = FullFoldProject.CreateOrSkip();
        const string guide = "---\narea: guides\ntype: guide\n---\n\n# Selected\n\n[Missing](./missing-selected.md)\n";
        File.WriteAllText(Path.Combine(stored, "selected.md"), guide);
        Assert.Equal(guide, File.ReadAllText(Path.Combine(alternate, "selected.md")));

        File.WriteAllText(Path.Combine(guides, "control.md"),
            "---\narea: guides\ntype: guide\n---\n\n# Control\n\n[Missing](./missing-control.md)\n");

        const string selectedFinding = @"(?m)^    - (?:Line [0-9]+: )?Broken link: \./missing-selected\.md$";
        const string controlFinding = @"(?m)^    - (?:Line [0-9]+: )?Broken link: \./missing-control\.md$";
        var both = Check(guides);
        Assert.Matches(selectedFinding, both);
        Assert.Matches(controlFinding, both);

        foreach (var scope in new[] { stored, alternate })
        {
            var output = Check(scope);
            Assert.Matches(selectedFinding, output);
            Assert.DoesNotMatch(controlFinding, output);
            Assert.Matches(@"(?m)^Found [0-9]+ errors, [0-9]+ warnings in 1 files\.$", output);
        }

        string Check(string scope)
        {
            var (code, output) = DydoCli.RunCombined("check", scope, "--root", root);
            Assert.True(code == ExitCodes.ValidationErrors, $"check {scope} exited {code}, expected 1:\n{output}");
            return output.Replace(root, "<root>", StringComparison.Ordinal).ReplaceLineEndings("\n");
        }
    }
}
