using DynaDocs.Tests;
using Reqnroll.xUnit.ReqnrollPlugin;

[assembly: AssemblyFixture(typeof(DeveloperProfileGuard))]

namespace DynaDocs.Tests;

using System.Runtime.CompilerServices;

/// <summary>
/// Keeps test runs out of the developer's own shell profile, however they are started (DYD-1843:
/// 478 copies of the completion block in a real ~/.bashrc). Before any test runs, the process gets a
/// <c>SHELL</c> init detects no profile for, which every child inherits; a case that names a real
/// shell also moves <c>HOME</c>. After the last test, dydo's own lines in the real profiles are
/// compared with those from before the first, and a difference fails the run.
/// </summary>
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

    // Only dydo's own lines, so a developer editing the profile during a run does not fail it.
    private static string DydoLines(string profile) => File.Exists(profile)
        ? string.Join('\n', File.ReadLines(profile).Where(line => line.Contains("dydo completions") || line.Contains("dydo shell completions")))
        : "";

    // The test console prints a failed cleanup's exception type and not its message, so the type says it.
    private sealed class TestRunWroteTheRealShellProfileException(IEnumerable<string> profiles)
        : Exception($"dydo's completion lines changed during this test run in: {string.Join(", ", profiles)}");
}
