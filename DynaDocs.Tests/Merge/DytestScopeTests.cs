namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// Which changes <c>dydo merge</c> takes to be covered by DYTEST: a project without it still merges, an uncovered PR is
/// told so, and a PR cannot take its own change out of what DYTEST checks (DYD-3496, as decided on 24 December).
/// </summary>
[Collection("Integration")]
public sealed class DytestScopeTests : DytestCase
{
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a project without DYTEST, or without a gate, still merges and is told that nothing was covered")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (a project without DYTEST still merges, and is told so)")]
    [InlineData("no profile", "this project has no dytest.profile.json")]
    [InlineData("no gate", "dytest.profile.json has no gate")]
    [InlineData("gate off", "the gate in dytest.profile.json is turned off")]
    [InlineData("no source", "the gate in dytest.profile.json lists no source")]
    public void AProjectDytestDoesNotGate_MergesAsNotCovered(string setup, string why)
    {
        OnTarget(setup switch
        {
            "no profile" => null,
            "no gate" => "{}",
            "gate off" => Profile(enabled: "false"),
            _ => Profile(sources: "[]")
        });
        OnTicket((Listed, "two\n"));

        AssertMergesNotCovered(why);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a change outside the listed source merges and is told it was not covered")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (a change DYTEST does not cover is said to be not covered, never green)")]
    [InlineData("docs/widget.md")]
    [InlineData("Other/Widget.cs")]
    [InlineData("source/Widget.cs")]
    [InlineData("Source/Widget.txt")]
    public void AChangeOutsideTheList_MergesAsNotCovered(string path)
    {
        OnTarget(Profile("""[{ "pattern": "Source/*", "owners": ["app.widget"] }]"""));
        _m.Run("config", "core.ignorecase", "false");
        OnTicket((path, "two\n"));

        AssertMergesNotCovered("the PR changes no source that dytest.profile.json has it check");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a PR that only deletes listed source can never get a green, and says what it deletes")]
    [Trait("Job", "edge: DYD-3496, decision of 24 December (deleted source has no green to ask for, and is named)")]
    public void ADeletedListedFile_MergesAsNotCovered_AndIsNamed()
    {
        OnTarget(Profile());
        _m.Run("rm", Listed);
        _m.Commit("ticket work");

        AssertMergesNotCovered($"the PR changes no source that dytest.profile.json has it check; it removes {Listed}, and DYTEST checks only files that remain");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a PR that takes its own change off the list would otherwise land unchecked")]
    [Trait("Job", "trap: DYD-3496, decision of 24 December (a PR cannot take its own change off DYTEST's list)")]
    [InlineData("unlisted")]
    [InlineData("gate off")]
    [InlineData("excluded")]
    [InlineData("profile gone")]
    public void APrThatTakesItsOwnChangeOffTheList_IsRefused(string how)
    {
        OnTarget(Profile());
        OnTicket((Listed, "two\n"), ("dytest.profile.json", how switch
        {
            "gate off" => Profile(enabled: "false"),
            "excluded" => Profile(exclusions: Excluding("Source/W*")),
            _ => Profile("[]")
        }));
        if (how == "profile gone")
        {
            _m.Run("rm", "dytest.profile.json");
            _m.Commit("no profile");
        }

        AssertStops(1, $"refused: the PR changes {Listed} and takes it off what dytest.profile.json has DYTEST check");
        Assert.Empty(_m.Scenario.DytestCalls);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a profile that cannot be read is refused with what is wrong, since what it covers is unknown")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (an unreadable profile is never read as covering nothing)")]
    [InlineData("{", "it is not JSON: ")]
    [InlineData("[]", "it is not a JSON object")]
    [InlineData("""{ "gate": { "enabled": true, "sources": [] } }""", "registry is not a list of objects")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true } }""", "sources is not a list of objects")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{}] } }""", "an entry has no pattern")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{ "pattern": "a.cs" }] } }""", "the source 'a.cs' has no owners")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{ "pattern": "a.cs", "owners": ["b"] }] } }""", "the registry leads 'b' to no top feature")]
    [InlineData("""{ "registry": [{ "id": "b", "parent": "b" }], "gate": { "enabled": true, "sources": [{ "pattern": "a.cs", "owners": ["b"] }] } }""", "the registry leads 'b' to no top feature")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [{ "pattern": "a\\b.cs", "owners": ["b"] }] } }""", "the pattern 'a\\b.cs' has a backslash")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true }, "gate": {} }""", "it is not JSON: ")]
    [InlineData("""{ "registry": [], "gate": { "enabled": true, "sources": [], "exclusions": {} } }""", "exclusions is not a list of objects")]
    public void AProfileThatCannotBeRead_IsRefused(string profile, string why)
    {
        OnTarget(Profile());
        OnTicket(("dytest.profile.json", profile));

        AssertStops(1, $"refused: dytest.profile.json in the combined tree cannot be read, so what DYTEST covers is unknown: {why}");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("the PR that repairs a broken profile can land")]
    [Trait("Job", "edge: DYD-3496, decision of 24 December (a broken profile on the target does not stop its own repair)")]
    public void ThePrThatRepairsTheProfile_Merges()
    {
        OnTarget("{");
        OnTicket(("dytest.profile.json", Profile()));

        AssertMergesNotCovered("the PR changes no source that dytest.profile.json has it check");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a listed file of any type DYTEST measures needs its green")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (every type DYTEST 0.2.0 measures is covered)")]
    [InlineData(".py")]
    [InlineData(".cs")]
    [InlineData(".ts")]
    [InlineData(".tsx")]
    [InlineData(".mts")]
    [InlineData(".cts")]
    [InlineData(".js")]
    [InlineData(".jsx")]
    [InlineData(".mjs")]
    [InlineData(".cjs")]
    public void AListedFileOfEachMeasuredType_NeedsAGreen(string type)
    {
        OnTarget(Profile("""[{ "pattern": "Source/*", "owners": ["app.widget"] }]"""));
        OnTicket(("Source/part" + type, "two\n"));

        AssertStops(1, $"the PR changes source DYTEST covers (Source/part{type})");
    }

    // The answers are Python's own: fnmatch.fnmatchcase(path, pattern).
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a pattern means to dydo what it means to DYTEST, sets of characters included")]
    [Trait("Job", "contract: DYTEST 0.2.0 gate/config.py (patterns are matched by Python's fnmatchcase)")]
    [InlineData("Gen/[ab].cs", "Gen/a.cs", true)]
    [InlineData("Gen/[ab].cs", "Gen/c.cs", false)]
    [InlineData("Gen/[a-c]x.cs", "Gen/bx.cs", true)]
    [InlineData("Gen/[!a-c].cs", "Gen/b.cs", false)]
    [InlineData("Gen/[!a-c].cs", "Gen/d.cs", true)]
    [InlineData("Gen/[]x].cs", "Gen/].cs", true)]
    [InlineData("Gen/[a-].cs", "Gen/-.cs", true)]
    [InlineData("Gen/[c-a].cs", "Gen/b.cs", false)]
    [InlineData("Gen/[!c-a].cs", "Gen/b.cs", true)]
    [InlineData("Gen/[ab.cs", "Gen/[ab.cs", true)]
    [InlineData("Gen/^[^a].cs", "Gen/^a.cs", true)]
    [InlineData("Gen/?.cs", "Gen/ab.cs", false)]
    [InlineData("*/part.cs", "Deep/Down/part.cs", true)]
    [InlineData("Gen/a+b.cs", "Gen/aab.cs", false)]
    public void APattern_MeansWhatItMeansToDytest(string pattern, string path, bool covered)
    {
        OnTarget(Profile($$"""[{ "pattern": "{{pattern}}", "owners": ["app"] }]"""));
        OnTicket((path, "two\n"));

        if (covered)
            AssertStops(1, $"the PR changes source DYTEST covers ({path})");
        else
            AssertMergesNotCovered("the PR changes no source that dytest.profile.json has it check");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a file the profile excludes was shown as covered by a green that never looked at it")]
    [Trait("Job", "trap: DYD-4233 B2 (an excluded file is not covered, whatever lists it)")]
    public void AnExcludedFile_IsNotCovered()
    {
        OnTarget(Profile(exclusions: Excluding("Source/*.g.cs")));
        OnTicket(("Source/Made.g.cs", "two\n"));
        AssertMergesNotCovered("the PR changes no source that dytest.profile.json has it check");

        OnTicket((Listed, "two\n"));
        Dytest("green");
        var (exit, _, stderr) = _m.Merge();
        Assert.True(exit == 0, stderr);
        Assert.EndsWith($"covering {Listed}; not covered by DYTEST: the PR's other changed files (1)", _m.Scenario.DytestNote, StringComparison.Ordinal);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a listed file that was changed and moved off the list landed unchecked")]
    [Trait("Job", "trap: DYD-4233 B3 (moving a file off the list is refused, as taking it off the list is)")]
    [InlineData("Other/Renamed.cs", "one\ntwo\nthree\nfour changed\n")]
    [InlineData("Other/Widget.cs", "nothing of it is left\n")]
    public void AListedFileMovedOffTheList_IsRefused(string to, string text)
    {
        OnTarget(Profile(), ("Source/Widget.cs", "one\ntwo\nthree\nfour\n"));
        _m.Run("rm", Listed);
        OnTicket((to, text));

        AssertStops(1, $"refused: the PR moves {Listed} to {to}, which dytest.profile.json does not have DYTEST check; list {to} in this PR");
        Assert.Empty(_m.Scenario.DytestCalls);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a file moved within the list, or listed under its new name in the same PR, needs a green like any other")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (what a move's refusal asks for works)")]
    public void AListedFileMovedAndListedAgain_NeedsAGreen()
    {
        OnTarget(Profile(), ("Source/Widget.cs", "one\ntwo\nthree\nfour\n"));
        _m.Run("rm", Listed);
        OnTicket(("Other/Widget.cs", "one\ntwo\nthree\nfour changed\n"), ("dytest.profile.json", Profile("""[{ "pattern": "Other/*.cs", "owners": ["app"] }]""")));

        AssertStops(1, "the PR changes source DYTEST covers (Other/Widget.cs)");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PR may shorten the list for files it does not change")]
    [Trait("Job", "contract: DYD-3496, decision of 24 December (only a PR's own change may not leave the list)")]
    public void APrThatTakesOtherFilesOffTheList_Merges()
    {
        OnTarget(Profile("""[{ "pattern": "Source/*.cs", "owners": ["app"] }, { "pattern": "Old/*.cs", "owners": ["app"] }]"""));
        OnTicket(("dytest.profile.json", Profile()), ("notes.md", "notes\n"));

        AssertMergesNotCovered("the PR changes no source that dytest.profile.json has it check");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a broken profile does not stop a PR that changes neither source nor the profile")]
    [Trait("Job", "edge: DYD-3496, decision of 24 December (a PR without source behaves as before, whatever the profile holds)")]
    public void ABrokenProfile_DoesNotStopAPrWithoutSource()
    {
        OnTarget("{");
        OnTicket(("notes.md", "notes\n"));

        var (exit, _, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
        Assert.StartsWith("note: not covered by DYTEST: dytest.profile.json cannot be read (it is not JSON: ", _m.Scenario.DytestNote, StringComparison.Ordinal);
        Assert.EndsWith("), and the PR changes no source; the review and the hosted checks stand alone", _m.Scenario.DytestNote, StringComparison.Ordinal);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a profile dydo could not read on the target let a PR take its own change off the list")]
    [Trait("Job", "trap: DYD-4229 2 (source changed beside the repair of a broken profile is refused)")]
    public void SourceChangedBesideTheRepairOfABrokenProfile_IsRefused()
    {
        OnTarget("{");
        OnTicket((Listed, "two\n"), ("dytest.profile.json", Profile("[]")));

        AssertStops(1, $"refused: the PR changes {Listed}, and dytest.profile.json on the target cannot be read, so whether DYTEST checked it there is unknown: it is not JSON: ");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Edge("a git that cannot show the change is a tool error, never a PR that changes nothing")]
    [Trait("Job", "edge: DYD-4230 A07, A08 (a failed git read stops the merge)")]
    [InlineData(Listed)]
    [InlineData("dytest.profile.json")]
    public void AChangeGitCannotShow_IsAToolError(string lost)
    {
        OnTarget(Profile(), (Listed, "one\ntwo\nthree\nfour\n"));
        _m.Run("rm", Listed);
        OnTicket(("Other/Moved.cs", "one\ntwo\nthree\nfour changed\n"));
        var blob = _m.Run("rev-parse", $"{_m.Tip}:{lost}");
        File.Delete(Path.Combine(_m.Scenario.Root, ".git", "objects", blob[..2], blob[2..]));

        AssertStops(2, "error: git could not show what the merge of ");
    }
}
