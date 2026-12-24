namespace DynaDocs.Tests.DytestTags;

using System.Reflection;
using Dytest.TestTags;

/// <summary>
/// DYTEST 0.2.0 never runs a test that names no feature, and its gate passes without a word about it (DYD-4225). So the
/// suite itself checks that a test with DYTEST's other tags names one, and that every merge test does.
/// </summary>
public sealed class OwnedTestsTests
{
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(OwnedTestsTests)), Trap("DYTEST's gate passed over a failing test that named no feature")]
    [Trait("Job", "trap: DYD-4225 DYTEST's gate passes over a test that names no feature")]
    public void EveryTestDytestShouldRun_NamesAFeature()
    {
        var tests = typeof(OwnedTestsTests).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<FactAttribute>() != null)
            .Where(method => method.DeclaringType!.Namespace == "DynaDocs.Tests.Merge"
                || method.GetCustomAttributes().Any(tag => tag is EndToEndTestAttribute or IntegrationTestAttribute or UnitTestAttribute))
            .ToList();

        Assert.NotEmpty(tests);
        Assert.Empty(tests.Where(method => method.GetCustomAttribute<FeatureAttribute>() == null).Select(method => $"{method.DeclaringType!.Name}.{method.Name}"));
    }
}
