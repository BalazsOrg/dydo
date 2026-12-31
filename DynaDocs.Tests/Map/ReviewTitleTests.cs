namespace DynaDocs.Tests.Map;

using DynaDocs.Services.Map;
using Dytest.TestTags;

public sealed class ReviewTitleTests
{
    [Theory]
    [Feature("dydo.map"), IntegrationTest(typeof(ReviewTitle)), Contract("dydo-commands-linear.md, Which ticket a Review judged (every ticket before the explanation counts, however the title joins them)")]
    [Trait("Job", "contract: dydo-commands-linear.md, Which ticket a Review judged (every ticket before the explanation counts, however the title joins them); trap: DYD-5106")]
    [InlineData("Review DYD-1 with DYD-3: both fixes", "1 3")]
    [InlineData("Review DYD-1 together with DYD-3", "1 3")]
    [InlineData("Review DYD-1 plus DYD-3 at e472f8ff: both", "1 3")]
    [InlineData("Review DYD-1 as well as DYD-3 · round 2", "1 3")]
    [InlineData("Review DYD-1 / DYD-3", "1 3")]
    [InlineData("Review DYD-1 round 2 at 00889264 with DYD-3 at e472f8ff: both", "1 3")]
    [InlineData("Review DYD-1 dydo merge and DYD-3 dydo archive · round 1", "1 3")]
    [InlineData("Review DYD-1 on the map and DYD-3 on the board: one rule", "1 3")]
    [InlineData("Review DYD-1 (the map) and DYD-3 (after DYD-5): both", "1 3")]
    [InlineData("Review r2: DYD-1 and DYD-3", "1 3")]
    [InlineData("Review DYD-1–DYD-3 and DYD-5: four fixes", "1 2 3 5")]
    [InlineData("Review DYD-1 – DYD-3: three fixes", "1 2 3")]
    [InlineData("Review DYD-1–3: three fixes", "1 2 3")]
    [InlineData("Review DYD-1 to DYD-3", "1 2 3")]
    [InlineData("Review of DYD-1, 2, 3 and 5: one rule", "1 2 3 5")]
    [InlineData("Review DYD-3–DYD-1", "1 3")]
    public void EveryTicketInTheNamedPart_IsNamed(string title, string expected) => Assert.Equal(expected, Named(title));

    [Theory]
    [Feature("dydo.map"), IntegrationTest(typeof(ReviewTitle)), Contract("dydo-commands-linear.md, Which ticket a Review judged (a ticket the explanation mentions is not judged)")]
    [Trait("Job", "contract: dydo-commands-linear.md, Which ticket a Review judged (a ticket the explanation mentions is not judged)")]
    [InlineData("Review DYD-1: the fixes after DYD-3 in the notes", "1")]
    [InlineData("Review DYD-1 after DYD-3 and DYD-5", "1")]
    [InlineData("Review DYD-1 against DYD-3", "1")]
    [InlineData("Review DYD-1 without DYD-3", "1")]
    [InlineData("Review round 2: DYD-1 C# hook plugins, scoped to the DYD-3 fix", "1")]
    [InlineData("Review DYD-1 at 00889264 · the wording fixes of DYD-3", "1")]
    [InlineData("Review DYD-1 on DYD-3's branch", "1")]
    [InlineData("Review DYD-1 - the rule DYD-3 asked for", "1")]
    [InlineData("Review DYD-1 (blocks DYD-3)", "1")]
    [InlineData("Review DYD-1 (blocks DYD-3", "1")]
    [InlineData("Review DYD-1, 3 shoulds", "1")]
    [InlineData("Review DYD-1 and 3.5.0", "1")]
    [InlineData("Review DYD-1, round 3", "1")]
    [InlineData("Review DYD-1 with ABC-3", "1")]
    [InlineData("Review DYD-1 and DYD-30", "1")]
    public void ATicketInTheExplanation_IsNotNamed(string title, string expected) => Assert.Equal(expected, Named(title));

    [Theory]
    [Feature("dydo.map"), IntegrationTest(typeof(ReviewTitle)), Contract("dydo-commands-linear.md, Which ticket a Review judged (a title that opens with no ticket names none, so the parent or the link decides)")]
    [Trait("Job", "contract: dydo-commands-linear.md, Which ticket a Review judged (a title that opens with no ticket names none, so the parent or the link decides)")]
    [InlineData("Review PR 587 after DYD-3: the updater's page")]
    [InlineData("Review the fix of DYD-3")]
    [InlineData("Review ABC-3 with DYD: both")]
    [InlineData("Read DYD-3")]
    public void ATitleThatOpensWithNoTicketOfItsTeam_NamesNone(string title)
    {
        Assert.False(new ReviewTitle("DYD-9", title).NamesAny);
        Assert.Equal("", Named(title));
    }

    private static string Named(string title)
    {
        var read = new ReviewTitle("DYD-9", title);
        return string.Join(' ', Enumerable.Range(1, 6).Where(number => read.Names($"DYD-{number}")));
    }
}
