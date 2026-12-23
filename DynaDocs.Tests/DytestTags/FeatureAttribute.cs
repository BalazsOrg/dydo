// Split from `dytest template xunit-tags` (DYTEST v0.2.0, Git blob 482c084a8b7b717a591e7aef993f3f846489d8aa):
// one declaration per file, its text unchanged. Change it only by re-running the template and splitting again.
// The template's own header, verbatim:
//
// dytest's xUnit test metadata, printed by `dytest template xunit-tags`. Add it to the test project, for example as
// tests/DytestTags.cs, and mark each test:
//
//   [Fact, Feature("calc"), IntegrationTest(typeof(Calc)), Contract("add sums two numbers")]
//
// dytest reads these attributes from the C# source by their short names, so their namespace is the project's choice.
// Feature names a registry id, as a string literal or a constant. Each suite test carries one level and at least one job.
namespace Dytest.TestTags;

/// <summary>Owner: the feature this test belongs to; repeat it for a test with several owners.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class FeatureAttribute(string owner) : Attribute
{
    public string Owner { get; } = owner;
}
