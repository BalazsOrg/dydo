namespace DynaDocs.Tests.Commands;

using Dytest.TestTags;

[Collection("Integration")]
[Trait("Job", "contract: DR 066 §4 and DYD-2943, dydo check reads each slug a decision record cites and fails only for one its project certainly lacks")]
public sealed partial class DecisionCitationTests : IDisposable
{
    private const string Reference = "---\narea: general\ntype: reference\n---\n\n";
    private const string Register = "| Slug | Statement | Retired or superseded by <slug> | Reason |\n| --- | --- | --- | --- |\n";
    private const string Record = "project/decisions/001-choice.md";
    private readonly string _root = Directory.CreateTempSubdirectory("dydo-citations-").FullName;

    public DecisionCitationTests()
    {
        Write("dydo.json", """{"version":1,"structure":{"root":"manual"},"scanExclude":["_system/.local/","agents/","project/decisions/drafts/"]}""");
        Write("manual/index.md", Reference + "# Handbook\n");
        Law("acme");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    [InlineData("area: project")]
    [InlineData("applies: []")]
    [InlineData("applies: new-ground")]
    [InlineData("applies: [new-ground]")]
    [InlineData("applies: [acme-time, 'acme-design-simple', \"acme-time\"] # why")]
    [InlineData("applies:\n  # why\n  - 'acme-design-simple'\n\n  - acme-time # axiom")]
    [InlineData("applies:\n- acme-time\nweighed: acme-time over acme-design-simple, because now")]
    [InlineData("applies: [acme-time,\n  acme-design-simple\n]")]
    [InlineData("weighed: ['acme-time over acme-design-simple, because \"a, b\", and acme-no over acme-never']")]
    [InlineData("weighed:\n  - \"acme-time over acme-design-simple, because: \\\"it's\\\" scarce\"\n  - acme-design-simple over acme-time, because it's\n    a longer - story")]
    [InlineData("weighed: \"acme-time over acme-design-simple, because PR #541 said so\"")]
    [InlineData("weighed: 'acme-time over acme-design-simple, because PR #541 said so' # why")]
    [InlineData("weighed:\n  - \"acme-time over acme-design-simple, because PR\n    #541\"\n  # why\n  - acme-time over acme-design-simple")]
    [InlineData("applies: >-\n  acme-time\n# why")]
    [InlineData("weighed: >-\n  acme-time over acme-design-simple\n# why")]
    [InlineData("weighed: >-\n  acme-time over acme-design-simple, because we want\n  long-term over short-term gains, and\n  speed over size")]
    [InlineData("notes:\n  applies: [acme-no]\nother: |\n  weighed: acme-no over acme-never")]
    public void KnownSuppliedCitationsPass(string fields) => Check(Decide(fields), errors: 0, warnings: 0);

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    [InlineData("applies: acme-no", "Line 6: applies cites 'acme-no'")]
    [InlineData("applies: [acme-time, 'acme-no']", "Line 6: applies cites 'acme-no'")]
    [InlineData("applies: acme-design", "Line 6: applies cites 'acme-design'")]
    [InlineData("applies: acme-tim", "Line 6: applies cites 'acme-tim'")]
    [InlineData("applies: acme-part", "Line 6: applies cites 'acme-part'")]
    [InlineData("applies: [acme-time,\n  acme-no]", "Line 7: applies cites 'acme-no'")]
    [InlineData("applies:\n  - acme-time\n  - acme-no", "Line 8: applies cites 'acme-no'")]
    [InlineData("weighed: acme-no over acme-time, because now", "Line 6: weighed winner cites 'acme-no'")]
    [InlineData("weighed: ['acme-time over acme-no, because a, b']", "Line 6: weighed loser cites 'acme-no'")]
    [InlineData("weighed:\n  - acme-time over acme-design-simple, because now\n  - acme-time over acme-no, because later", "Line 8: weighed loser cites 'acme-no'")]
    [InlineData("weighed: \"acme-time over acme-no, because #1\"", "Line 6: weighed loser cites 'acme-no'")]
    [InlineData("applies:\n  acme-no", "Line 7: applies cites 'acme-no'")]
    [InlineData("applies: [acme-time, # why\n  acme-no # why\n]", "Line 7: applies cites 'acme-no'")]
    [InlineData("applies:\n  # why\n  [acme-no]", "Line 8: applies cites 'acme-no'")]
    [InlineData("applies:\n  -\n    acme-no", "Line 7: applies cites 'acme-no'")]
    [InlineData("weighed: >-\n  acme-time over acme-no,\n  because PR\n  #541 said so", "Line 6: weighed loser cites 'acme-no'")]
    [InlineData("weighed:\n  - |-\n    acme-time over acme-no, because now", "Line 7: weighed loser cites 'acme-no'")]
    public void AnUnknownSlugIsAnErrorWhenTheListIsComplete(string fields, string finding)
    {
        var output = Check(Decide(fields), errors: 1, warnings: 0);
        Assert.Contains("project/decisions/001-choice.md", output);
        Assert.Contains(finding, output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void AMentionNeitherDeclaresNorRulesOutASlug()
    {
        var output = Check(Decide("applies: [acme-prose, acme-example, acme-listed]"), errors: 0, warnings: 3);
        Assert.Contains("applies cites 'acme-prose', which dydo cannot confirm: skills/engineering/acme-principles/SKILL.md mentions it", output);
        Assert.Contains("applies cites 'acme-listed', which dydo cannot confirm: the document titled 'acme Axioms' mentions it", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    [InlineData("SKILL.md", "  - [acme-more](resources/acme-more.md) - Nested.\n")]
    [InlineData("SKILL.md", "\n## More\n\n| Slug | When |\n| --- | --- |\n| [acme-more](resources/acme-more.md) | Now |\n")]
    [InlineData("SKILL.md", "\n## More\n\n[acme-more](resources/acme-more.md) - No bullet.\n")]
    [InlineData("SKILL.md", "- [acme-other](resources/acme-other.md), [acme-more](resources/acme-more.md) - Two links.\n")]
    [InlineData("SKILL.md", "\n## More\n\n> - [acme-more](resources/acme-more.md) - Quoted.\n")]
    [InlineData("SKILL.md", "\n## More\n\n**More.** Named only by its title.\n")]
    [InlineData("SKILL.md", "\n### acme-more\n\nIts own heading.\n")]
    [InlineData("SKILL.md", "- [acme-other](resources/acme-other.md) - One.\n\n  **More.** Under another entry.\n")]
    [InlineData("axioms.md", "\n### acme-more\n\nBelow another axiom.\n")]
    [InlineData("axioms.md", "\n### More\n\nNamed only by its title.\n")]
    [InlineData("axioms.md", "\n- **acme-more** as a list item\n")]
    [InlineData("axioms.md", "\nAlso _acme-more_, in emphasis.\n")]
    [InlineData("retired.md", "\nacme-more | Text | retired | Gone |\n")]
    public void ASlugDeclaredInALayoutDydoDoesNotReadIsNeverAnError(string source, string addition)
    {
        var file = Source(source);
        File.WriteAllText(file, File.ReadAllText(file).Replace("## Related\n", "") + addition);
        var output = Check(Decide("applies: [acme-more]"), errors: 0, warnings: 1);
        Assert.Contains("applies cites 'acme-more', which dydo cannot confirm", output);
        Assert.Contains(Named(source), output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void APrincipleWhoseIndexEntryIsMissingIsNeverAnError()
    {
        Write("skills/engineering/acme-principles/resources/acme-more.md", "# More\n");
        Assert.Contains("skills/engineering/acme-principles/resources/acme-more.md",
            Check(Decide("applies: [acme-more]"), errors: 0, warnings: 1));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("an index entry dydo does not read was reported as absent")]
    [InlineData("  - [acme-more](resources/acme-more.md) - Nested.\n")]
    [InlineData("\n> - [acme-more](resources/acme-more.md) - Quoted.\n")]
    [InlineData("- [acme-more](./resources/acme-more.md) - Dotted.\n")]
    [InlineData("- [acme-other](resources/acme-other.md), [acme-more](resources/acme-more.md) - Two links.\n")]
    [Trait("Job", "trap: DYD-3906 an index entry dydo does not read was reported as absent")]
    public void AnEntryInAFormDydoDoesNotReadIsNotCalledAbsent(string entry)
    {
        File.AppendAllText(Source("SKILL.md"), entry);
        Write("skills/engineering/acme-principles/resources/acme-more.md", "# More\n");
        var output = Check(Decide("applies: [acme-more]"), errors: 0, warnings: 1);
        Assert.Contains("acme-more.md has no entry dydo reads in the index", output);
        Assert.Contains("'- [acme-more](resources/acme-more.md)'", output);
        Assert.DoesNotContain("not as an entry", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("an index nested too deep to parse, or without end, stopped the check with exit 2")]
    [InlineData(">", 1_000)]
    [InlineData("\n", 2_000_000)]
    [Trait("Job", "trap: DYD-3909 an index nested too deep to parse, or without end, stopped the check with exit 2")]
    public void AnIndexDydoCannotReadToItsEndIsAWarning(string part, int count)
    {
        File.AppendAllText(Source("SKILL.md"), "\n" + string.Concat(Enumerable.Repeat(part, count)));
        var output = Check(Decide("applies: [acme-no]"), errors: 0, warnings: 1);
        Assert.Contains("skills/engineering/acme-principles/SKILL.md has a part dydo does not read", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Trap("documents sharing a title repeated every reason for every slug")]
    [Trait("Job", "trap: DYD-3905 documents sharing a title repeated every reason for every slug")]
    public void DocumentsSharingATitleAreOneReasonHoweverManyThereAre()
    {
        foreach (var copy in Enumerable.Range(1, 5))
            Write($"manual/law/acme/copy-{copy}.md", Reference + "# acme Axioms\n\n### acme-more\n");
        var output = Check(Decide("applies: [acme-more, acme-time]"), errors: 0, warnings: 1);
        Assert.Contains("cannot confirm: the document titled 'acme Axioms' exists 6 times\n", output.ReplaceLineEndings("\n"));
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a list dydo cannot read doubled the check's time with each entry")]
    [InlineData("acme-time , ", 40, "")]
    [InlineData("acme-time , ", 40, "# why\n  acme-time")]
    [InlineData("  acme-time ,\n", 40, "  # why\n  acme-time\n")]
    [InlineData(" ", 100_000, "#")]
    [Trait("Job", "trap: DYD-3852 a list dydo cannot read doubled the check's time with each entry")]
    public void AListDydoCannotReadIsGivenUpAtOnce(string part, int count, string end)
    {
        var output = Check(Decide("applies: [acme-time" + string.Concat(Enumerable.Repeat(part, count)) + end), errors: 0, warnings: 1);
        Assert.Contains("Line 6: applies has an entry dydo cannot read", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a slug of 40,000 characters exhausted memory")]
    [InlineData("applies: [{0}]")]
    [InlineData("weighed: acme-time over {0}, because now")]
    [Trait("Job", "trap: DYD-3851 a slug of 40,000 characters exhausted memory")]
    public void ASlugFarTooLongIsOneShortWarning(string fields)
    {
        var output = Check(Decide(string.Format(fields, "a" + string.Concat(Enumerable.Repeat("-a", 20_000)))), errors: 0, warnings: 1);
        Assert.True(output.Length < 2_000, $"{output.Length} characters of output");
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    [InlineData("skills/engineering/acme-principles/SKILL.md", null)]
    [InlineData("skills/engineering/acme-principles/SKILL.md", "# Principles\n\n- **A title.** Without a slug.\n")]
    [InlineData("manual/law/acme/axioms.md", null)]
    [InlineData("manual/law/acme/axioms.md", Reference + "# acme Axioms\n\n## acme-time\n\n## Still unnamed\n")]
    [InlineData("manual/law/acme/retired.md", null)]
    [InlineData("manual/law/acme/retired.md", Reference + "# acme Retired Principles\n\nNone.\n")]
    [InlineData("manual/law/acme/retired.md", Reference + "# acme Retired Principles\n\n" + Register + "| an old one | Text | retired | Gone |\n")]
    public void AnUnknownSlugIsAWarningWhenTheListIsIncomplete(string source, string? content)
    {
        File.Delete(Path.Combine(_root, source));
        if (content != null) Write(source, content);
        var output = Check(Decide("applies: [acme-no]"), errors: 0, warnings: 1);
        Assert.Contains("applies cites 'acme-no'", output);
        Assert.Contains(Named(Path.GetFileName(source)), output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void AKnownSlugPassesWhateverElseIsMissing()
    {
        Directory.Delete(Path.Combine(_root, "skills"), recursive: true);
        File.Delete(Path.Combine(_root, "manual", "law", "acme", "retired.md"));
        Check(Decide("applies: [acme-time]"), errors: 0, warnings: 0);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a list kept only in its skill folder, or only in a document with a capitalised title, must still be looked up, or its declared slugs warn")]
    [InlineData("skills/engineering/acme-principles/SKILL.md", "# Principles\n\n## Design\n\n- [acme-simple](resources/acme-simple.md) - Now.\n", "acme-simple")]
    [InlineData("manual/law/axioms.md", Reference + "# Acme Axioms\n\n## acme-time\n", "acme-time")]
    [Trait("Job", "trap: DYD-4642 a list kept only in its skill folder, or only in a document with a capitalised title, must still be looked up, or its declared slugs warn")]
    public void ADeclaredSlugPassesWhicheverPlaceAloneHoldsTheList(string source, string content, string slug)
    {
        Directory.Delete(Path.Combine(_root, "skills"), recursive: true);
        Directory.Delete(Path.Combine(_root, "manual", "law"), recursive: true);
        Write(source, content);
        Check(Decide($"applies: [{slug}]"), errors: 0, warnings: 0);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void ASlugOfNoListInTheProjectIsAWarning() =>
        Assert.Contains("applies cites 'tech-simple'", Check(Decide("applies: [tech-simple, acme-time]"), errors: 0, warnings: 1));

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void ARetiredSlugStillResolvesButWeighingItIsAWarning()
    {
        Write("manual/law/acme/retired.md", Reference + "# acme Retired Principles\n\n" + Register +
            "| `acme-old` | First | retired | Obsolete |\n| acme-early | Second | superseded by `acme-time` | Changed |\n");
        var output = Check(Decide("applies: [acme-old, acme-early]\nweighed: acme-old over acme-early, because then"), errors: 0, warnings: 2);
        Assert.Contains("Line 7: weighed winner cites 'acme-old'", output);
        Assert.Contains("Line 7: weighed loser cites 'acme-early'", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void TheShippedDydoReferenceConfirmsDydoSlugsButCannotRefuteOne()
    {
        Write("manual/reference/dydo-principles.md", Reference +
            "# dydo Principles\n\n## Axioms\n\n### dydo-time\n\n- `dydo-listed`\n\n## Principles\n\n### Design\n\n#### dydo-design-simple\n");
        var output = Check(Decide("applies: [dydo-time, dydo-design-simple, dydo-listed]"), errors: 0, warnings: 1);
        Assert.Contains("applies cites 'dydo-listed'", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void AProductNameMayHoldAHyphen()
    {
        Law("acme-shop");
        var output = Check(Decide("applies: [acme-shop-time, acme-shop-no]"), errors: 1, warnings: 0);
        Assert.Contains("applies cites 'acme-shop-no'", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    [InlineData("applies: [acme-time")]
    [InlineData("applies: {acme: time}")]
    [InlineData("applies:\n  acme: time")]
    [InlineData("applies:\n  - 'acme-time")]
    [InlineData("applies: acme-time\napplies: acme-time")]
    [InlineData("weighed: acme-time beats acme-design-simple")]
    [InlineData("weighed: acme-time over acme-design-simple. Because now")]
    [InlineData("weighed: [acme-time over acme-design-simple, because now]")]
    [InlineData("weighed: acme-time over acme-design-simple and acme-no, because x")]
    [InlineData("weighed: acme-time over acme-design-simple, acme-no, because x")]
    [InlineData("weighed: acme-time over acme-design-simple over acme-no, because x")]
    [InlineData("weighed:\n  acme-time over acme-design-simple, because a\n  acme-time over acme-no, because b")]
    [InlineData("weighed: |\n  acme-time over acme-design-simple, because a\n  acme-time over acme-no")]
    public void AnUnreadableEntryIsAWarning(string fields) => Check(Decide(fields), errors: 0, warnings: 1);

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 066 §4 checks the cited slugs")]
    public void AnUnreadableEntryHidesNoOther() =>
        Check(Decide("weighed:\n  - 'unfinished\n  - acme-one over acme-two, because now"), errors: 2, warnings: 1);

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo check <path> reports only on the decision records it selects")]
    [Trait("Job", "contract: dydo check <path> reports only on the decision records it selects")]
    public void OnlySelectedDecisionRecordsAreReported()
    {
        var selected = Decide("applies: acme-selected");
        Decide("applies: acme-neighbor", "project/decisions/002-other.md");
        Decide("applies: acme-draft", "project/decisions/drafts/003-draft.md");
        Decide("applies: acme-elsewhere", "elsewhere/004-far.md");
        Write("manual/project/decisions/guide.md", "---\narea: project\ntype: guide\napplies: acme-guide\n---\n\n# Guide\n");
        Assert.Contains("acme-selected", Check(selected, errors: 1, warnings: 0));
        var folder = Check(Path.GetDirectoryName(selected)!, errors: 2, warnings: 0, files: 3);
        Assert.Contains("acme-selected", folder);
        Assert.Contains("acme-neighbor", folder);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("duplicate keys sent writers looking for an unreadable entry")]
    [InlineData("applies", "acme-time")]
    [InlineData("weighed", "acme-time over acme-design-simple, because now")]
    [Trait("Job", "trap: DYD-4412 duplicate keys sent writers looking for an unreadable entry")]
    public void RepeatedCitationFields_AreNamedAsDuplicates(string field, string entry)
    {
        var output = Check(Decide($"{field}: {entry}\n{field}: {entry}"), errors: 0, warnings: 1);
        Assert.Contains($"Line 7: duplicate {field}", output);
        Assert.DoesNotContain("cannot read", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("examples in the law pages hid unknown citations")]
    [InlineData("~~~\n# acme Axioms\n~~~\n\n# Example\n")]
    [InlineData("# Example\n\n```\n```\n")]
    [Trait("Job", "trap: DYD-4998 and DYD-5149 examples in the law pages hid unknown citations")]
    public void Examples_DoNotChangeWhichAxiomsAreKnown(string example)
    {
        if (example.StartsWith('#')) File.AppendAllText(Source("axioms.md"), example);
        else Write("manual/reference/example.md", Reference + example);
        Check(Decide("applies: acme-time"), errors: 0, warnings: 0);
        Check(Decide("applies: acme-no"), errors: 1, warnings: 0);
    }

}
