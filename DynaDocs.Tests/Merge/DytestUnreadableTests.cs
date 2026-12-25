namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using Dytest.TestTags;

/// <summary>
/// A profile DYTEST 0.2.0 refuses to load says nothing about what is covered, so <c>dydo merge</c> never takes it to cover
/// nothing (dydo/reference/dydo-merge-dytest.md). Each refusal's way out is one that works.
/// </summary>
[Collection("Integration")]
public sealed class DytestUnreadableTests : DytestCase
{
    private const string NoListedSource = "the PR changes no source that dytest.profile.json has it check";
    private const string OwnPr = "; repair the profile in a PR of its own, and merge that one first";

    private static string From(string source) => $$"""[{ "pattern": "{{source}}", "owners": ["app.widget"] }]""";

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a target profile that DYTEST refuses to load was not refused by name: listed source merged as not covered, or the command crashed")]
    [Trait("Job", "trap: DYD-4286 a profile DYTEST refuses to load is unreadable, not empty")]
    [InlineData("enabled as text", "gate.enabled is not true or false")]
    [InlineData("no enabled", "gate.enabled is not true or false")]
    [InlineData("a gate that is a list", "gate is not an object")]
    [InlineData("an exclusion of maintained source", "the exclusion of 'Source/*.cs' is not of the kind generated, vendor or minified")]
    [InlineData("an exclusion without a kind", "the exclusion of 'Source/*.cs' is not of the kind generated, vendor or minified")]
    [InlineData("an exclusion without a reason", "an entry's reason is missing or is no text")]
    [InlineData("an exclusion with a field of its own", "the exclusion of 'Source/*.cs' has a field DYTEST does not know")]
    [InlineData("a pattern from the current folder", "DYTEST refuses the pattern './Source/*.cs'")]
    [InlineData("a pattern from the root of the disk", "DYTEST refuses the pattern '/Source/*.cs'")]
    [InlineData("a pattern with half a character", "it holds text that is not Unicode")]
    [InlineData("a field named with half a character", "it holds text that is not Unicode")]
    public void ATargetProfileDytestCannotLoad_StopsAChangeToSource(string what, string why)
    {
        var sound = Profile(exclusions: Excluding("Source/*.cs"));
        OnTarget(what switch
        {
            "enabled as text" => Profile(enabled: "\"true\""),
            "no enabled" => Profile().Replace("\"enabled\": true,", "", StringComparison.Ordinal),
            "a gate that is a list" => """{ "gate": [{ "enabled": true }] }""",
            "an exclusion of maintained source" => sound.Replace("\"generated\"", "\"maintained\"", StringComparison.Ordinal),
            "an exclusion without a kind" => sound.Replace("\"kind\": \"generated\", ", "", StringComparison.Ordinal),
            "an exclusion without a reason" => sound.Replace(", \"reason\": \"a tool writes it\"", "", StringComparison.Ordinal),
            "an exclusion with a field of its own" => sound.Replace("\"reason\"", "\"until\": \"later\", \"reason\"", StringComparison.Ordinal),
            "a pattern from the current folder" => Profile(From("./Source/*.cs")),
            "a pattern from the root of the disk" => Profile(From("/Source/*.cs")),
            "a pattern with half a character" => Profile(From("\\ud800")),
            _ => Profile().Replace("\"registry\"", "\"\\ud800\": 1, \"registry\"", StringComparison.Ordinal)
        });
        OnTicket((Listed, "two\n"));

        var said = AssertStops(1, $"refused: dytest.profile.json in the combined tree cannot be read, so what DYTEST covers is unknown: {why}");
        Assert.Contains(OwnPr, said, StringComparison.Ordinal);
        Assert.Empty(_m.Scenario.DytestCalls);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("the refusal said to correct a broken target profile in the same PR, which was then refused too")]
    [Trait("Job", "trap: DYD-4287 5 the way out of a broken profile on the target is the one that works")]
    public void ABrokenTargetProfile_RepairedInAPrOfItsOwn_LetsTheNextOneThrough()
    {
        OnTarget("{");
        OnTicket(("Other/Tool.cs", "two\n"));
        Assert.Contains(OwnPr, AssertStops(1, "refused: dytest.profile.json in the combined tree cannot be read"), StringComparison.Ordinal);

        _m.Run("switch", "ticket");
        _m.Run("reset", "--hard", "HEAD~1");
        OnTicket(("dytest.profile.json", Profile()));
        SyncTicket(_m.MergeInto(MergeScenario.Target, "ticket"));
        OnTicket(("Other/Tool.cs", "two\n"));

        AssertMergesNotCovered(NoListedSource);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PR that breaks a sound profile is told to correct it in the same PR, and that works")]
    [Trait("Job", "contract: dydo-merge-dytest.md a PR that breaks the profile is refused with what is wrong")]
    public void AProfileThisPrBreaks_IsCorrectedInThisPr()
    {
        OnTarget(Profile());
        OnTicket(("Other/Tool.cs", "two\n"), ("dytest.profile.json", "{"));
        AssertStops(1, "it is not JSON: ");
        Assert.Contains("; correct it in this PR", _m.Merge(dryRun: true).Stderr, StringComparison.Ordinal);

        OnTicket(("dytest.profile.json", Profile()));

        AssertMergesNotCovered(NoListedSource);
    }
}
