namespace DynaDocs.Tests.DytestTags;

using System.Reflection;
using Dytest.TestTags;

/// <summary>
/// What DYTEST 0.2.0 does not say about the tests it should run. It never runs one that names no feature, and its gate
/// passes without a word about it (DYD-4225). One whose name holds an emoji or a line separator keeps the gate from ever
/// turning green (DYD-4222), and so does one that is skipped on Linux, so a class for Windows alone names none.
/// </summary>
public sealed class OwnedTestsTests
{
    [Fact]
    [Feature("dydo.merge"), UnitTest(needs: "a way to ask DYTEST which tests it will not run or match", notBuilt: "DYTEST 0.2.0 has none"), Trap("DYTEST's gate passed over a failing test that named no feature")]
    [Trait("Job", "trap: DYD-4225 DYTEST's gate passes over a test that names no feature")]
    public void EveryTestDytestShouldRun_NamesAFeature_UnlessItIsForWindowsAlone()
    {
        var tests = Tests();

        Assert.NotEmpty(tests);
        Assert.Empty(tests.Where(method => method.GetCustomAttribute<FeatureAttribute>() == null != IsForWindowsAlone(method)).Select(Name));
    }

    [Fact]
    [Feature("dydo.merge"), UnitTest(needs: "a way to ask DYTEST which tests it will not run or match", notBuilt: "DYTEST 0.2.0 has none"), Trap("an emoji or a line separator in a test's name kept DYTEST's gate from turning green")]
    [Trait("Job", "trap: DYD-4222 DYTEST cannot match a test whose name holds an emoji or a line separator")]
    public void NoTestDytestShouldRun_HasANameItCannotMatch()
    {
        var texts = Tests().SelectMany(method => method.GetCustomAttributes<InlineDataAttribute>()
            .SelectMany(row => row.GetData(method)).SelectMany(arguments => (arguments ?? []).OfType<string>().Concat((arguments ?? []).OfType<string[]>().SelectMany(all => all)))
            .Select(text => (Test: Name(method), Text: text)));

        Assert.DoesNotContain(texts, one => one.Text.Any(character => char.IsSurrogate(character) || Separators.Contains(character)));
    }

    private const string Separators = "\u000b\u000c\u001c\u001d\u001e\u0085\u2028\u2029";

    private static bool IsForWindowsAlone(MethodInfo method) => method.DeclaringType!.Name.EndsWith("WindowsTests", StringComparison.Ordinal);

    private static string Name(MethodInfo method) => $"{method.DeclaringType!.Name}.{method.Name}";

    private static List<MethodInfo> Tests() =>
    [
        .. typeof(OwnedTestsTests).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<FactAttribute>() != null)
            .Where(method => method.DeclaringType!.Namespace == "DynaDocs.Tests.Merge"
                || method.GetCustomAttributes().Any(tag => tag is EndToEndTestAttribute or IntegrationTestAttribute or UnitTestAttribute))
    ];
}
