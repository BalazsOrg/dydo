using DynaDocs.Tests;
using Reqnroll.xUnit.ReqnrollPlugin;

[assembly: AssemblyFixture(typeof(DeveloperProfileGuard))]

namespace DynaDocs.Tests;

using System.Runtime.CompilerServices;

public sealed class DeveloperProfileGuard : IDisposable
{
    private static string[] _profiles = [];
    private static string[] _before = [];

    [ModuleInitializer]
    internal static void HideTheShell()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        _profiles =
        [
            Path.Combine(home, ".bashrc"),
            Path.Combine(home, ".bash_profile"),
            Path.Combine(home, ".zshrc"),
            Path.Combine(documents, "PowerShell", "Microsoft.PowerShell_profile.ps1"),
        ];
        _before = _profiles.Select(DydoLines).ToArray();
        Environment.SetEnvironmentVariable("SHELL", "dydo-test-no-shell");
    }

    public void Dispose()
    {
        var written = _profiles.Where((profile, index) => DydoLines(profile) != _before[index]).ToList();
        if (written.Count > 0)
            throw new TestRunWroteTheRealShellProfileException(written);
    }

    private static string DydoLines(string profile) => File.Exists(profile)
        ? string.Join('\n', File.ReadLines(profile).Where(line => line.Contains("dydo completions") || line.Contains("dydo shell completions")))
        : "";

    private sealed class TestRunWroteTheRealShellProfileException(IEnumerable<string> profiles)
        : Exception($"dydo's completion lines changed during this test run in: {string.Join(", ", profiles)}");
}
