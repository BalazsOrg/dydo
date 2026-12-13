namespace DynaDocs.Tests.Services;

using DynaDocs.Services;

public class CompletionProviderTests
{
    [Theory]
    [Trait("Job", "trap: top-level suggestions can drift from the public command names")]
    [InlineData("check")]
    [InlineData("fix")]
    [InlineData("index")]
    [InlineData("init")]
    [InlineData("adopt")]
    [InlineData("graph")]
    [InlineData("guard")]
    [InlineData("version")]
    [InlineData("help")]
    [InlineData("completions")]
    [InlineData("complete", false)]
    [InlineData("validate")]
    [InlineData("map")]
    [InlineData("survey")]
    public void TopLevelCommands_ContainsCommand(string command, bool shouldBeOffered = true)
    {
        var completions = CompletionProvider.GetCompletions(1, ["dydo"]).ToList();
        if (shouldBeOffered)
            Assert.Contains(command, completions);
        else
            Assert.DoesNotContain(command, completions);
    }

    [Fact]
    public void TopLevelCommands_ExcludesRetiredWorkCommands()
    {
        var completions = CompletionProvider.GetCompletions(1, ["dydo"]).ToList();

        Assert.DoesNotContain("task", completions);
        Assert.DoesNotContain("issue", completions);
        Assert.DoesNotContain("review", completions);
    }
}
