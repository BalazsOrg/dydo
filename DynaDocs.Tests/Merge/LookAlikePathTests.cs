namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using Dytest.TestTags;

/// <summary>
/// <c>dydo merge</c> into <c>master</c> on a path that only looks like one <c>guardPaths</c> lists
/// (dydo/reference/dydo-merge-into-master.md, What guards the branch): a file system may read the two names as one.
/// </summary>
[Collection("Integration")]
public sealed class LookAlikePathTests : MasterMerge
{
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a listed path under a name that some file systems read as the same one landed")]
    [Trait("Job", "trap: DYD-4452 a listed path under a name that some file systems read as the same one landed")]
    [InlineData(".github/", ".github\u200C/workflows/ci.yml")]
    [InlineData(".github/", ".github\uFE0F/workflows/ci.yml")]
    [InlineData(".github/", ".git\U000E0068hub/workflows/ci.yml")]
    [InlineData(".github/workflows/", ".github/workflow\u017F/ci.yml")]
    [InlineData("master.txt", "ma\uFB06er.txt")]
    [InlineData("Gu\u00E1rd/", "Gua\u0301rd/new.cs")]
    public void AListedPathUnderALookAlikeName_IsRefused(string entry, string path)
    {
        _m.CommitOn(Master, "a file to list", ("Gu\u00E1rd/old.cs", "text\n"));
        ListOnMaster($"""["{entry}"]""");
        CommitNamed(path);

        AssertRefused($"refused: PR #7 changes what guards master ({path})");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("an ordinary letter outside ASCII makes another name, so the path is not a listed one")]
    [Trait("Job", "contract: DYD-4452 (an ordinary letter outside ASCII makes another name, so the path is not a listed one)")]
    [InlineData(".github\u00E9/workflows/ci.yml")]
    [InlineData(".g\u00EFthub/ci.yml")]
    [InlineData("Gu\u00E1rd/Rules.cs")]
    public void ANameWithAnOrdinaryLetter_StillLands(string path)
    {
        CommitNamed(path);

        AssertLands();
    }
}
