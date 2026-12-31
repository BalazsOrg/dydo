namespace DynaDocs.Tests.EndToEnd;

public class EndToEndFixture
{
    public string DllPath { get; } = BuiltIn(AppContext.BaseDirectory);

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
