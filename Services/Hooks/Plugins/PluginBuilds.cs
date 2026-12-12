namespace DynaDocs.Services.Hooks.Plugins;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

/// <summary>
/// The C# library builds of this process (DR 075 §8). Only a guard daemon builds, for as long as it serves
/// (<see cref="Enable"/>). A build is the daemon's own work, never a call's: it runs <c>dotnet build</c> in the
/// background, Release, its intermediate files under the library's state and its output in a folder of its own that no
/// later build writes, so a loaded build never locks the next one out. A build past <see cref="Deadline"/> is stopped,
/// and every build still running is stopped, with each process it started, when the daemon stops serving.
/// </summary>
internal static class PluginBuilds
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OutputGrace = TimeSpan.FromSeconds(10);
    private static readonly HashSet<Process> Running = [];
    private static int _daemons;

    /// <summary>Whether this process builds: true while a guard daemon in it serves.</summary>
    public static bool Enabled => Volatile.Read(ref _daemons) > 0;

    /// <summary>Lets this process build until the result is disposed, which stops every build still running.</summary>
    public static IDisposable Enable()
    {
        Interlocked.Increment(ref _daemons);
        return new Serving();
    }

    /// <summary>The output folder of <paramref name="build"/>, under the library's <paramref name="state"/>.</summary>
    public static string OutputOf(string state, string build) => Path.Combine(state, "builds", build);

    /// <summary>Starts a build of <paramref name="sources"/> in the background.</summary>
    public static PluginBuild Start(PluginSources sources, string state)
    {
        var build = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8];
        return new PluginBuild(sources.Fingerprint, Task.Run(() => Run(sources, state, build)));
    }

    /// <summary>Removes every build output but <paramref name="build"/>'s; one still loaded elsewhere stays until a later try.</summary>
    public static void RemoveAllBut(string state, string build)
    {
        var builds = new DirectoryInfo(Path.Combine(state, "builds"));
        try
        {
            foreach (var other in builds.EnumerateDirectories().Where(other => other.Name != build))
                TryRemove(other.FullName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing to remove, or nothing that can be listed now.
        }
    }

    // Never throws: whatever stops a build is what went wrong with it.
    private static string? Run(PluginSources sources, string state, string build)
    {
        var output = OutputOf(state, build);
        try
        {
            Directory.CreateDirectory(state);
            if (Dotnet(sources, state, output) is { } error)
            {
                TryRemove(output);
                return error;
            }

            new GoodBuild(sources.Fingerprint, build, AssemblyIn(output)).Write(state);
            return null;
        }
        catch (Exception ex)
        {
            TryRemove(output);
            return ex.Message;
        }
    }

    private static string? Dotnet(PluginSources sources, string state, string output)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(sources.Project)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in (string[])["build", sources.Project, "--configuration", "Release", "--output", output,
            "--artifacts-path", Path.Combine(state, "artifacts"), "--disable-build-servers", "-p:EnableDynamicLoading=true",
            "-nologo", "-tl:off", "-v:q", "-clp:NoSummary"])
            start.ArgumentList.Add(argument);

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new HookFailedException("dotnet build did not start");
        }
        catch (Win32Exception ex)
        {
            return $"dotnet build could not start, and a C# hook needs the .NET SDK: {ex.Message}";
        }

        using (process)
        using (Track(process))
        {
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(Deadline))
            {
                Stop(process);
                return $"the build ran past {Deadline.TotalSeconds.ToString(CultureInfo.InvariantCulture)} s, so it was stopped";
            }

            if (process.ExitCode == 0)
                return null;
            var text = Task.WaitAll([stdout, stderr], OutputGrace) ? stdout.Result + "\n" + stderr.Result : "";
            return FirstError(text, sources) ?? $"dotnet build exited {process.ExitCode.ToString(CultureInfo.InvariantCulture)}";
        }
    }

    // MSBuild's form: "<file>(<line>,<column>): error <code>: <message> [<project>]". The file is shown as the library is,
    // from the project root with forward slashes, and the project is left off.
    private static string? FirstError(string text, PluginSources sources)
    {
        const string Error = ": error ";
        var line = text.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Contains(Error, StringComparison.Ordinal));
        if (line == null)
            return null;
        var project = line.LastIndexOf(" [", StringComparison.Ordinal);
        if (project > 0 && line.EndsWith(']'))
            line = line[..project];
        var at = line.IndexOf(Error, StringComparison.Ordinal);
        var root = sources.Project[..^sources.Library.Length];
        return line[..at].Replace(root, "", StringComparison.Ordinal).Replace('\\', '/') + line[at..];
    }

    // The assembly whose dependency file the build wrote; a library's dependencies are copied beside it.
    private static string AssemblyIn(string output)
    {
        const string DependencyFile = ".deps.json";
        var assemblies = Directory.GetFiles(output, "*" + DependencyFile)
            .Select(file => Path.GetFileName(file)[..^DependencyFile.Length] + ".dll")
            .Where(assembly => File.Exists(Path.Combine(output, assembly)))
            .ToList();
        return assemblies.Count == 1
            ? assemblies[0]
            : throw new HookFailedException($"its build left {assemblies.Count} assemblies with a dependency file in its output, where one was due");
    }

    private static IDisposable Track(Process process)
    {
        lock (Running)
        {
            if (Enabled)
            {
                Running.Add(process);
                return new Tracked(process);
            }
        }

        Stop(process);
        throw new HookFailedException("the guard daemon stopped serving, and its builds with it");
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It exited already, or part of its tree could not be stopped.
        }
    }

    private static void TryRemove(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still loaded somewhere; a later build removes it.
        }
    }

    private sealed class Tracked(Process process) : IDisposable
    {
        public void Dispose()
        {
            lock (Running)
                Running.Remove(process);
        }
    }

    private sealed class Serving : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1 || Interlocked.Decrement(ref _daemons) > 0)
                return;
            Process[] running;
            lock (Running)
                running = [.. Running];
            foreach (var process in running)
                Stop(process);
        }
    }
}
