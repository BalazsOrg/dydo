namespace DynaDocs.Tests.EndToEnd;

using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

public sealed class EndToEndFixtureTests : IDisposable
{
    private readonly string _folder = FixtureRoot.CreateFolder("dydo-e2e-build-");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [Feature("dydo.cli"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("without a Debug build the fixture ran `dotnet build` with the machine's settings before any case had a folder; it names what is missing and builds nothing")]
    [InlineData]
    [InlineData("dydo.dll")]
    [InlineData("dydo.dll", "dydo.deps.json")]
    [Trait("Job", "trap: DYD-4910 without a Debug build the fixture ran `dotnet build` with the machine's settings before any case had a folder; it names what is missing and builds nothing")]
    public void WithoutACompleteBuild_TheFixtureNamesWhatIsMissing_AndBuildsNothing(params string[] present)
    {
        foreach (var name in present) File.WriteAllText(Path.Combine(_folder, name), "");

        var error = Assert.Throws<InvalidOperationException>(() => EndToEndFixture.BuiltIn(_folder));

        Assert.Contains(_folder, error.Message);
        Assert.Contains("dydo.runtimeconfig.json", error.Message);
        Assert.All(present, name => Assert.DoesNotContain(name, error.Message));
        Assert.Equal(present.Order(StringComparer.Ordinal), Directory.GetFileSystemEntries(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }
}
