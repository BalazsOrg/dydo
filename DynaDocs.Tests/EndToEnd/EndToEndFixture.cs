namespace DynaDocs.Tests.EndToEnd;

/// <summary>
/// The built dydo the process cases start: the one this build put beside the tests, in the configuration they
/// run in. It starts no build. This runs before any case has a folder, and a build here would write wherever the
/// machine's build settings point (DYD-4910).
/// </summary>
public class EndToEndFixture
{
    public string DllPath { get; } = BuiltIn(AppContext.BaseDirectory);

    /// <summary>The dydo.dll in <paramref name="folder"/>, or a refusal that names each file a started dydo would miss there.</summary>
    internal static string BuiltIn(string folder)
    {
        string[] needed = ["dydo.dll", "dydo.runtimeconfig.json", "dydo.deps.json", OperatingSystem.IsWindows() ? "dydo.exe" : "dydo"];
        var missing = needed.Where(name => !File.Exists(Path.Combine(folder, name))).ToList();
        return missing.Count == 0
            ? Path.Combine(folder, "dydo.dll")
            : throw new InvalidOperationException($"{folder} holds no complete build of dydo: {string.Join(", ", missing)} missing. " +
                "The tests start no build; build DynaDocs.Tests in the configuration you run it in.");
    }
}
