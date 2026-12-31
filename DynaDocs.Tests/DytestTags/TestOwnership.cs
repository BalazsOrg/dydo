namespace Dytest.TestTags;

using System.Reflection;
using System.Text.Json;

internal static class TestOwnership
{
    public static IEnumerable<MethodInfo> Tests() =>
        typeof(TestOwnership).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<FactAttribute>() != null);

    public static void Check()
    {
        var tests = Tests().ToList();
        Assert.NotEmpty(tests);

        using var profile = ReadProfile();
        var registry = profile.RootElement.GetProperty("registry").EnumerateArray()
            .Select(row => row.GetProperty("id").GetString()).ToHashSet(StringComparer.Ordinal);

        bool HasTags(MethodInfo method)
        {
            var tags = method.GetCustomAttributes().ToList();
            return tags.OfType<FeatureAttribute>().ToList() is [var feature] && registry.Contains(feature.Owner)
                && tags.Count(tag => tag is EndToEndTestAttribute or IntegrationTestAttribute or UnitTestAttribute) == 1
                && tags.Any(tag => tag is ContractAttribute or TrapAttribute or EdgeAttribute or PinAttribute);
        }

        Assert.Empty(tests.Where(method => !HasTags(method)).Select(method => $"{method.DeclaringType!.FullName}.{method.Name}"));
    }

    private static JsonDocument ReadProfile()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "dytest.profile.json");
            if (File.Exists(path)) return JsonDocument.Parse(File.ReadAllBytes(path));
        }
        throw new FileNotFoundException($"Could not locate dytest.profile.json above {AppContext.BaseDirectory}");
    }
}
