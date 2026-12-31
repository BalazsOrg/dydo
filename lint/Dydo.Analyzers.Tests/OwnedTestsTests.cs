using Dytest.TestTags;

namespace Dydo.Analyzers.Tests;

public sealed class OwnedTestsTests
{
    [Fact]
    [Feature("dydo.analyzers"), UnitTest(needs: "a gate that rejects unregistered test owners", notBuilt: "DYTEST 0.2.0 silently omits them"), Trap("a missing or misspelled owner left an analyzer test out of the gate")]
    [Trait("Job", "trap: DYD-5631 a missing or misspelled owner left an analyzer test out of the gate")]
    public void EveryAnalyzerTestNamesAFeature_OneLevelAndAJob() => TestOwnership.Check();
}
