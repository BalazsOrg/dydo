namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;

public class EndToEndFixture : IDisposable
{
    public string DllPath { get; }

    public EndToEndFixture()
    {
        var projectDir = FindProjectDirectory();
        DllPath = Path.Combine(projectDir, "bin", "Debug", "net10.0", "dydo.dll");

        if (!File.Exists(DllPath))
        {
            var psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "build -c Debug",
                WorkingDirectory = projectDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            using var process = Process.Start(psi)!;
            process.WaitForExit(120000);

            if (process.ExitCode != 0 || !File.Exists(DllPath))
            {
                throw new InvalidOperationException(
                    $"Failed to build project. DLL not found at: {DllPath}");
            }
        }
    }

    public void Dispose() { }

    private static string FindProjectDirectory()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir, "DynaDocs.csproj")))
                return dir;

            // Check parent (we're in DynaDocs.Tests/bin/Debug/net10.0)
            var parent = Path.GetDirectoryName(dir);
            if (parent != null)
            {
                var siblingPath = Path.Combine(parent, "DynaDocs", "DynaDocs.csproj");
                if (File.Exists(siblingPath))
                    return Path.Combine(parent, "DynaDocs");

                var grandparent = Path.GetDirectoryName(parent);
                if (grandparent != null)
                {
                    siblingPath = Path.Combine(grandparent, "DynaDocs.csproj");
                    if (File.Exists(siblingPath))
                        return grandparent;
                }
            }

            dir = parent;
        }

        // Last resort: use relative path from test output directory
        // DynaDocs.Tests/bin/Debug/net10.0 -> DynaDocs (4 levels up, then into DynaDocs)
        var fallback = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        if (File.Exists(Path.Combine(fallback, "DynaDocs.csproj")))
            return fallback;

        throw new InvalidOperationException(
            $"Could not find DynaDocs.csproj. Started from: {AppContext.BaseDirectory}");
    }
}
