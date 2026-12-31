namespace DynaDocs.Tests.Commands;

using DynaDocs.Commands;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class CompletionsCommandTests
{
    [Fact]
    [Feature("dydo.completions"), EndToEndTest, Trap("top-level completion offered an unregistered command")]
    [Trait("Job", "trap: DYD-1523 top-level completion offered the unregistered command complete")]
    public void Complete_FirstWord_OffersOnlyRegisteredPublicCommands()
    {
        var candidates = Candidates("1", "dydo");
        var publicCommands = DydoRootCommand.Create().Subcommands
            .Select(command => command.Name)
            .Where(name => !name.StartsWith('_'))
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(candidates);
        Assert.All(candidates, candidate => Assert.Contains(candidate, publicCommands));
    }

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Trap("top-level completion omitted mode and statechart")]
    [Trait("Job", "trap: DYD-1227 top-level completion omitted mode and statechart")]
    [InlineData("mode")]
    [InlineData("statechart")]
    public void Complete_FirstWord_OffersCommand(string command)
    {
        Assert.Contains(command, Candidates("1", "dydo"));
    }

    [Fact]
    [Feature("dydo.completions"), EndToEndTest, Trap("completion did not offer survey board")]
    [Trait("Job", "trap: DYD-3890 completion did not offer survey board")]
    public void Complete_AfterSurvey_OffersBoard()
    {
        Assert.Equal(["board"], Candidates("2", "dydo", "survey"));
    }

    private static List<string> Candidates(params string[] words)
    {
        var (code, stdout, _) = DydoCli.Run(["_complete", .. words]);
        Assert.Equal(0, code);
        return stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToList();
    }
}
