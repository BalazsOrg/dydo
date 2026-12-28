namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// The PRs into a default branch that <c>dydo merge</c> leaves to the user's click (4.0.0 spec R27): one-way, not
/// clearly two-way, or touching what guards master. When it cannot tell, it refuses.
/// </summary>
[Collection("Integration")]
public sealed class MasterRefusalTests : MasterMerge
{
    #region The door

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the body declares the PR two-way, alone or with a sentence after it")]
    [Trait("Job", "contract: 4.0.0 spec R26 (the body declares the PR two-way, alone or with a sentence after it)")]
    [InlineData("**Door:** two-way\r\n\r\n")]
    [InlineData("\n**Door:** Two-way.\n")]
    [InlineData("**Door:** two-way. A revert restores the old text.\n")]
    public void ATwoWayDoor_IsRead(string lead)
    {
        _m.Lead = lead;

        AssertLands();
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PR declared one-way waits for the user's click")]
    [Trait("Job", "contract: 4.0.0 spec R27 (a PR declared one-way waits for the user's click)")]
    [InlineData("**Door:** one-way: it migrates data; restore the backup\n\n")]
    [InlineData("**Door:** One-way by kind, because it changes the guard.\n\n")]
    [InlineData("**Door:** <two-way | one-way: what a revert cannot undo>\n\n")]
    [InlineData("**Door:** two-way. The migration is one-way.\n\n")]
    [InlineData("**Door:** two-way. Part of it is one_way: it rotates the signing key.\n\n")]
    [InlineData("**Door:** two-way. Part of it is one\u200B-way: it rotates the signing key.\n\n")]
    [InlineData("**Door:** two-way\n\n**Door:** one-way: it migrates data\n\n")]
    [InlineData("**Door:** two-way\n\n- **Door**: one-way\n\n")]
    [InlineData("**Door:** two-way\n\n**Door (revised):** one-way: it drops the users table\n\n")]
    [InlineData("**Door:** two-way\n\nCorrection: this PR is one-way; it rotates the signing key.\n\n")]
    [InlineData("**Door:** two-way\n\nThe migration makes this one\nway only.\n\n")]
    [InlineData("**Door:** two-way\n\nThis is one -- way.\n\n")]
    public void ABodyThatSaysOneWay_IsRefused(string lead)
    {
        _m.Lead = lead;

        AssertRefused("refused: PR #7's body says one-way, so it lands on master by the user's click; a two-way PR's body says that nowhere");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PR that declares no door, or an unclear one, waits for the user's click")]
    [Trait("Job", "contract: 4.0.0 spec R26 (a PR that declares no door, or an unclear one, waits for the user's click)")]
    [InlineData("")]
    [InlineData("**Door:**\n\n")]
    [InlineData("**Door:** two-way?\n\n")]
    [InlineData("**Door:** two-way for the code, but it migrates data\n\n")]
    [InlineData("**Door:** not two-way\n\n")]
    [InlineData("Door: two-way\n\n")]
    [InlineData("This PR's door is two-way.\n\n")]
    [InlineData("Widgets get a frame.\n\n**Door:** two-way\n\n")]
    [InlineData("<!--\n**Door:** two-way\n-->\n\n")]
    [InlineData("**Door:** two-way\n\n**Door:** two-way\n\n")]
    [InlineData("**Door:** two-way\n\n**Door update:** the migration cannot be reverted\n\n")]
    [InlineData("**Door:** two-way\n\n**Doors:** see below\n\n")]
    [InlineData("**Door:** two-way\n\n_Door_ - it drops the users table\n\n")]
    [InlineData("**Door:** two-way\n\n1. A new door: it drops the users table\n\n")]
    [InlineData("**Door:** two-way\n\nCorrection: this PR is not two-way after all.\n\n")]
    [InlineData("**Door:** two-way\n\nIt stopped being two\nway.\n\n")]
    [InlineData("**Door:** two-way. No longer two-way: it drops the users table.\n\n")]
    public void ADoorThatIsMissingOrUnclear_IsRefused(string lead)
    {
        _m.Lead = lead;

        AssertRefused("refused: PR #7 does not clearly declare itself two-way, so it lands on master by the user's click; "
            + "a two-way PR's body opens with '**Door:** two-way', alone or followed by a full stop, and has the words door and two-way nowhere else");
    }

    // The word may sit where its author never looks, such as the title in a ticket's link.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a refusal over the body quotes the line it is about"), Trap("a word in a link's URL")]
    [Trait("Job", "contract: dydo-merge-into-master (a refusal over the body quotes the line it is about); trap: DYD-4066 a word in a link's URL")]
    [InlineData("Closes [DYD-12](https://linear.app/acme/issue/DYD-12/say-one-way-nowhere).", "refused: PR #7's body says one-way, ")]
    [InlineData("Closes [DYD-13](https://linear.app/acme/issue/DYD-13/open-the-door).", "refused: PR #7 does not clearly declare itself two-way, ")]
    [InlineData("It is two-way, like the last one.", "refused: PR #7 does not clearly declare itself two-way, ")]
    public void ARefusalOverTheBody_QuotesTheLine(string line, string refusal)
    {
        _m.Lead = $"**Door:** two-way\n\nA frame.\n{line}\n\n";

        Assert.EndsWith($": '{line}'", AssertRefused(refusal).TrimEnd());
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("the quote hid the word the refusal is about")]
    [Trait("Job", "trap: DYD-4090 the quote hid the word the refusal is about")]
    [InlineData("a word past the cut", "...theme theme theme theme theme theme theme theme door theme theme theme theme theme theme theme theme...")]
    [InlineData("a match over a line end", "It is one  way.")]
    [InlineData("a word above the door line", "This one is two-way.")]
    [InlineData("marks that move the text", "A  door , here.")]
    [InlineData("tag characters", "A   door here.")]
    [InlineData("faces at both cuts", "...{faces}doors {faces}...")]
    public void TheQuote_ShowsTheWordThatRefused(string what, string quote)
    {
        var theme = string.Concat(Enumerable.Repeat("theme ", 40));
        var faces = string.Concat(Enumerable.Repeat("\U0001F600", 60));
        _m.Lead = what switch
        {
            "a word past the cut" => $"{TwoWay}\n\n{theme}door {theme}\n\n",
            "a match over a line end" => $"{TwoWay}\n\nIt is one\n\nway.\n\n",
            "a word above the door line" => $"This one is two-way.\n\n{TwoWay}\n\n",
            "tag characters" => $"{TwoWay}\n\nA\U000E0069\U000E0070\uFE0Fdoor here.\n\n",
            "faces at both cuts" => $"{TwoWay}\n\n{faces}doors {faces}\n\n",
            _ => $"{TwoWay}\n\nA\u2028\u202Edoor\u202C, here.\n\n"
        };

        Assert.EndsWith($": '{quote.Replace("{faces}", faces[..48])}'", AssertRefused("refused: PR #7").TrimEnd());
    }

    #endregion

    #region What guards master

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a PR that changes what guards master is one-way whatever its door says")]
    [Trait("Job", "contract: 4.0.0 spec R27 (a PR that changes what guards master is one-way whatever its door says)")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("Guard/Rules.cs")]
    [InlineData(".github/actions/new.yml")]
    [InlineData("dydo.json")]
    public void AChangeToWhatGuardsMaster_IsRefused(string path)
    {
        _m.CommitOn("ticket", "guard work", (path, "{}\n"));

        AssertRefused($"refused: PR #7 changes what guards master ({path}), so it is one-way and lands by the user's click");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("moving a guarded file away changes what guards master")]
    [Trait("Job", "contract: 4.0.0 spec R27 (moving a guarded file away changes what guards master)")]
    public void AGuardedFileMovedAway_IsRefused()
    {
        _m.Run("mv", "Guard/Rules.cs", "Rules.cs");
        _m.Commit("move the rule");

        AssertRefused("refused: PR #7 changes what guards master (Guard/Rules.cs), so it is one-way");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a file the list does not name keeps a two-way PR two-way")]
    [Trait("Job", "contract: 4.0.0 spec R27 (a file the list does not name keeps a two-way PR two-way)")]
    public void AFileBesideAGuardedOne_StillLands()
    {
        _m.CommitOn("ticket", "docs", ("Guard/docs/Rules.cs", "text\n"), ("Guard/readme.md", "text\n"));

        AssertLands();
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the list is the user's decision, so master without a readable one takes nothing on this route")]
    [Trait("Job", "contract: 4.0.0 spec R27 (the list is the user's decision, so master without a readable one takes nothing on this route)")]
    [InlineData("{}")]
    [InlineData("""{ "guardPaths": null }""")]
    [InlineData("""{ "guardPaths": ".github/" }""")]
    [InlineData("""{ "guardPaths": [".github/", null] }""")]
    [InlineData("not json")]
    [InlineData(null)]
    public void MasterWithoutAReadableList_IsRefused(string? config)
    {
        if (config == null)
        {
            _m.Run("switch", Master);
            _m.Run("rm", "--cached", "dydo.json");
            _m.Run("commit", "-m", "no dydo.json");
        }
        else
        {
            _m.CommitOn(Master, "another dydo.json", ("dydo.json", config));
        }
        _m.Run("switch", "-f", "ticket");
        _m.Run("merge", "--no-edit", Master);
        File.WriteAllText(Path.Combine(_m.Scenario.Root, "dydo.json"), """{ "guardPaths": [] }""");

        AssertRefused($"refused: dydo.json on master at {_m.Tip[..12]} holds no readable guardPaths");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a listed path is guarded whatever a file under it is called or is"), Trap("a newline or a backslash in the name, another case of dydo.json, one in a folder, which dydo reads for that folder")]
    [Trait("Job", "contract: 4.0.0 spec R27 (a listed path is guarded whatever a file under it is called or is); trap: DYD-4034 a newline or a backslash in the name, DYD-4040 another case of dydo.json, DYD-4063 one in a folder, which dydo reads for that folder")]
    [InlineData(".github/workflows/x\ny.yml", "100644")]
    [InlineData("Guard/a\\b.cs", "100644")]
    [InlineData("Guard/a\nb.cs", "100644")]
    [InlineData(".github/actions/linked", "160000")]
    [InlineData(".GITHUB/workflows/ci.yml", "100644")]
    [InlineData("DYDO.JSON", "100644")]
    [InlineData("docs/dydo.json", "100644")]
    [InlineData("docs/deep/Dydo.Json", "100644")]
    public void AnOddlyNamedFileOnAListedPath_IsRefused(string path, string mode)
    {
        CommitNamed(path, mode);

        AssertRefused("refused: PR #7 changes what guards master (");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a name that some file systems read as dydo.json landed")]
    [Trait("Job", "trap: DYD-4089 a name that some file systems read as dydo.json landed")]
    [InlineData("docs/dydo.j\u017Fon")]
    [InlineData("docs/DYDO\u200C.json")]
    public void ANameAFileSystemReadsAsDydoJson_IsRefused(string path)
    {
        CommitNamed(path);

        AssertRefused($"refused: PR #7 changes what guards master ({path})");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a name that only ends like dydo.json is no config, so it lands")]
    [Trait("Job", "contract: dydo-merge-into-master (only a dydo.json is a config, so a name that only ends like it lands)")]
    public void ANameThatOnlyEndsLikeDydoJson_StillLands()
    {
        CommitNamed("docs/mydydo.json");

        AssertLands();
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a listed folder that is itself a link was not covered")]
    [Trait("Job", "trap: DYD-4038 a listed folder that is itself a link was not covered")]
    public void ALinkAtAListedFoldersOwnPath_IsGuarded()
    {
        _m.Run("switch", Master);
        _m.Run("update-index", "--add", "--cacheinfo", $"160000,{_m.Base},vendor/guard");
        _m.Run("commit", "-m", "a submodule");
        _m.Run("reset", "-q", "--hard");
        ListOnMaster("""["vendor/guard/"]""");
        _m.Run("update-index", "--cacheinfo", $"160000,{_m.Tip},vendor/guard");
        _m.Run("commit", "-m", "move the submodule");

        AssertRefused("refused: PR #7 changes what guards master (vendor/guard)");
    }

    // The list fails shut: a slip in it would otherwise guard less than it says, and say nothing.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("an entry that matches no file on master shuts the route and is named"), Trap("an entry that matched no file guarded nothing, unsaid")]
    [Trait("Job", "contract: 4.0.0 spec R27, trap: DYD-4039 (an entry that matches no file on master shuts the route and is named)")]
    [InlineData(" ")]
    [InlineData("/")]
    [InlineData("..")]
    [InlineData("/.github/")]
    [InlineData("./.github/")]
    [InlineData("foo/../.github/")]
    [InlineData(".github/./workflows/")]
    [InlineData("{.github,Guard}/")]
    [InlineData("[.]github/")]
    [InlineData(".github/workflows/*.{yml,yaml}")]
    [InlineData("!.github/")]
    [InlineData(".githib/")]
    public void AnEntryThatMatchesNothing_ShutsTheRoute(string entry)
    {
        ListOnMaster($"""["dydo.json", "{entry}"]""");

        AssertRefused($"refused: guardPaths in dydo.json on master at {_m.Tip[..12]} lists '{entry}', which matches no file there");
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("each way to write an entry guards the file it names")]
    [Trait("Job", "contract: 4.0.0 spec R27 (each way to write an entry guards the file it names)")]
    [InlineData(".github")]
    [InlineData(".github/")]
    [InlineData(".github/**")]
    [InlineData("**/workflows/")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData(".github/workflows/ci.yml/")]
    [InlineData(".github/*/ci.*")]
    public void EveryWayToWriteAnEntry_GuardsItsFile(string entry)
    {
        ListOnMaster($"""["{entry}"]""");
        _m.CommitOn("ticket", "ci", (".github/workflows/ci.yml", "on: [push, pull_request]\n"));

        AssertRefused("refused: PR #7 changes what guards master (.github/workflows/ci.yml)");
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a byte-order mark is no part of the text")]
    [Trait("Job", "contract: configuration dydo.json (a byte-order mark is no part of the text)")]
    public void AListBehindAByteOrderMark_IsRead()
    {
        ListOnMaster("\uFEFF{ \"guardPaths\": [\".github/\"] }");

        AssertLands();
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("an empty list is a decision: only dydo.json itself is guarded")]
    [Trait("Job", "contract: 4.0.0 spec R27 (an empty list is a decision: only dydo.json itself is guarded)")]
    public void AnEmptyList_GuardsOnlyDydoJson()
    {
        ListOnMaster("[]");
        _m.CommitOn("ticket", "ci", (".github/workflows/ci.yml", "on: [push, pull_request]\n"));

        AssertLands();
    }

    // Direct writes can pass such a rule on an account GitHub lets past it, so the route never leans on GitHub to stop it.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a rule of master's the command does not check itself is refused, never bypassed")]
    [Trait("Job", "contract: dydo-merge-into-master (a rule of master's the command does not check itself is refused, never bypassed)")]
    [InlineData("a ruleset asks for a pull request", "refused: master's rules ask for pull_request")]
    [InlineData("branch protection", "refused: master has branch protection")]
    [InlineData("a reply that does not say", "refused: master has branch protection")]
    public void ARuleOfMastersItDoesNotCheck_IsRefused(string rule, string refusal)
    {
        _m.Arrange = rule != "a ruleset asks for a pull request"
            ? () => ServeBranch("enabled", rule == "branch protection" ? JsonValue.Create(true) : null)
            : () => _m.GitHub.On("GET", _m.RulesPath, Reply(200, """[{ "type": "deletion" }, { "type": "pull_request" }]"""));

        AssertRefused(refusal);
    }

    // The first read of the rules is the only one that asks for every kind.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a rule on master that was cut off GitHub's answer was not seen")]
    [Trait("Job", "trap: DYD-4791 (a rule on master that was cut off GitHub's answer was not seen)")]
    public void ARuleThatWasCutOff_StopsTheMerge()
    {
        _m.Arrange = () => _m.GitHub.On("GET", _m.RulesPath, Gh(200, """[{ "type": "deletion" }, { "type": """, exit: 1, error: "unexpected EOF"), Reply(200, "[]"));

        var (exit, stdout, stderr) = _m.Merge();

        Assert.True(exit == 2, $"exit {exit}: {stdout}{stderr}");
        Assert.Contains("GitHub answered HTTP 200, but gh ended with an error: unexpected EOF", stderr, StringComparison.Ordinal);
        Assert.Empty(_m.GitHub.Writes);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("rules a fast-forward of master keeps do not refuse")]
    [Trait("Job", "contract: dydo-merge-into-master (rules a fast-forward of master keeps do not refuse)")]
    public void RulesTheMergeKeeps_StillLetItLand()
    {
        _m.Arrange = () => _m.GitHub.On("GET", _m.RulesPath, Reply(200, """[{ "type": "deletion" }, { "type": "non_fast_forward" }]"""));

        AssertLands();
    }

    #endregion

    #region Which branch

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the default branch's refusal is lifted for master or main alone, and only where GitHub and origin/HEAD agree")]
    [Trait("Job", "contract: DR 061 §2 (the default branch's refusal is lifted for master or main alone, and only where GitHub and origin/HEAD agree)")]
    [InlineData("master", "trunk", null, "refused: master is a default branch name (this repository's default is trunk)")]
    [InlineData("master", "master", "trunk", "refused: master is this repository's default branch, but the local origin/HEAD names trunk")]
    [InlineData("master", "feature/x", "master", "refused: master is this repository's default branch (master)")]
    [InlineData("trunk", "trunk", null, "refused: trunk is this repository's default branch (trunk)")]
    [InlineData("Master", "Master", null, "refused: Master is this repository's default branch (Master)")]
    public void AnyOtherDefaultBranch_IsRefused(string target, string defaultBranch, string? originHead, string refusal)
    {
        if (originHead != null)
            _m.Run("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/" + originHead);
        DefaultBranchIs(defaultBranch);
        _m.Arrange = () =>
        {
            var pull = ServedPull();
            pull["base"]!["ref"] = target;
            _m.GitHub.On("GET", Pulls, Reply(200, pull));
        };

        AssertRefused(refusal);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("main is the route's other name")]
    [Trait("Job", "contract: DR 061 §2 (main is the route's other name)")]
    public void Main_IsMergedIntoLikeMaster()
    {
        using var main = new RealMerge(into: "main") { Lead = TwoWay + "\n\n" };
        main.GitHub.On("GET", Repo, Reply(200, new JsonObject { ["full_name"] = "acme/widgets", ["default_branch"] = "main", ["node_id"] = RepositoryId }));
        main.CommitOn("main", "a list", ("dydo.json", """{ "guardPaths": [] }"""));
        main.MergeInto("ticket", "main");
        main.CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"));

        var (exit, stdout, stderr) = main.Merge(dryRun: true);

        Assert.True(exit == 0, stderr);
        Assert.Contains($"would merge {main.Head[..12]} into main at {main.Tip[..12]} (PR #7)", Lines(stdout));
    }

    #endregion
}
