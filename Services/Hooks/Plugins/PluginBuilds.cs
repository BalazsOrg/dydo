namespace DynaDocs.Services.Hooks.Plugins;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

/// <summary>
/// The C# library builds of this process (DR 075 §8). Only a guard daemon builds, for as long as it serves
/// (<see cref="Enable"/>). A build is the daemon's own work, never a call's: it runs <c>dotnet build</c> in the
/// background, Release, its intermediate files under the library's state and its output in a folder of its own that no
/// later build writes, so a loaded build never locks the next one out. A build records what MSBuild read for it in the
/// archive of its binary log: every project file and import of every project it reached, and each project's compiler
/// inputs, which a target the build imports after each project's <c>Directory.Build.targets</c> adds to the log. A
/// project that sets <c>CustomAfterDirectoryBuildTargets</c> itself keeps its own, and records its imports only. A build
/// past <see cref="Deadline"/> is stopped, and every build still running is stopped, with each process it started, when
/// the daemon stops serving.
/// </summary>
internal static class PluginBuilds
{
    private const string InputsTargets = """
        <Project>
          <Target Name="DydoHookInputs" BeforeTargets="CoreCompile">
            <ItemGroup>
              <_DydoHookInput Include="@(Compile);@(EmbeddedResource);@(AdditionalFiles);@(EditorConfigFiles);@(EmbeddedFiles);@(LinkResource);@(CustomAdditionalCompileInputs)" />
              <_DydoHookInput Include="$(KeyOriginatorFile);$(ApplicationIcon);$(Win32Resource);$(Win32Manifest)" />
              <EmbedInBinlog Include="@(_DydoHookInput->'%(FullPath)')" />
            </ItemGroup>
          </Target>
        </Project>
        """;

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

    /// <summary>
    /// Builds <paramref name="sources"/>, on the caller's thread: the library's build worker. A good build is not yet the
    /// library's: the library records it as its good build once it has loaded it. Never throws: whatever stops a build is
    /// what went wrong with it.
    /// </summary>
    public static PluginBuildResult Build(PluginSources sources, string state)
    {
        var build = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8];
        var output = OutputOf(state, build);
        var log = Path.Combine(state, build + ".binlog");
        try
        {
            Directory.CreateDirectory(state);
            File.WriteAllText(Path.Combine(state, "inputs.targets"), InputsTargets);
            var (assembly, error, read) = Dotnet(sources, state, output, log);
            if (assembly == null)
                TryRemove(output);
            return new(build, assembly, error, read);
        }
        catch (Exception ex)
        {
            TryRemove(output);
            return new(build, null, ex.Message, null);
        }
        finally
        {
            TryDelete(log);
            TryDelete(Archive(log));
        }
    }

    /// <summary>Removes the output of <paramref name="build"/>, one that did not load.</summary>
    public static void Remove(string state, string build) => TryRemove(OutputOf(state, build));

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

    // The library's assembly in the output folder, or what went wrong; and what the build read, when it recorded it.
    private static (string? Assembly, string? Error, IReadOnlyDictionary<string, string>? Read) Dotnet(PluginSources sources, string state, string output, string log)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(sources.Project)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        // An environment variable, so a project that sets the property itself keeps its own.
        start.Environment["CustomAfterDirectoryBuildTargets"] = Path.Combine(state, "inputs.targets");
        foreach (var argument in (string[])["build", sources.Project, "--configuration", "Release", "--output", output,
            "--artifacts-path", Path.Combine(state, "artifacts"), "--disable-build-servers", "-p:EnableDynamicLoading=true",
            "-nologo", "-tl:off", "-v:q", "-clp:NoSummary", "-getTargetResult:Build", "-getProperty:NetCoreRoot",
            "-getProperty:NuGetPackageFolders", $"-bl:{log};ProjectImports=ZipFile"])
            start.ArgumentList.Add(argument);

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new HookFailedException("dotnet build did not start");
        }
        catch (Win32Exception ex)
        {
            return (null, $"dotnet build could not start, and a C# hook needs the .NET SDK: {ex.Message}", null);
        }

        using (process)
        using (Track(process))
        {
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(Deadline))
            {
                Stop(process);
                return (null, $"the build ran past {Deadline.TotalSeconds.ToString(CultureInfo.InvariantCulture)} s, so it was stopped", null);
            }

            var finished = Task.WaitAll([stdout, stderr], OutputGrace);
            var (targetPath, installed) = Reported(finished ? stdout.Result : "");
            var read = Recorded(Archive(log), sources.Project, [.. installed, state]);
            if (process.ExitCode == 0)
                return (AssemblyIn(targetPath, output), null, read);
            var text = finished ? stdout.Result + "\n" + stderr.Result : "";
            return (null, FirstError(text, sources) ?? $"dotnet build exited {process.ExitCode.ToString(CultureInfo.InvariantCulture)}", read);
        }
    }

    // The archive MSBuild writes beside a binary log, of every file the build read.
    private static string Archive(string log) => Path.ChangeExtension(log, ".ProjectImports.zip");

    // What the build reported (-getTargetResult, -getProperty): the declared project's own target path, which its Build
    // target names, and the folders of the SDK and of the package caches, which no edit of the library's changes.
    private static (string? TargetPath, List<string> Installed) Reported(string result)
    {
        string? targetPath = null;
        var installed = new List<string>();
        try
        {
            using var json = JsonDocument.Parse(result);
            if (json.RootElement.TryGetProperty("Properties", out var properties))
            {
                foreach (var property in properties.EnumerateObject())
                    installed.AddRange((property.Value.GetString() ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }

            targetPath = json.RootElement.GetProperty("TargetResults").GetProperty("Build").GetProperty("Items")
                .EnumerateArray().Select(item => item.GetProperty("FullPath").GetString()).FirstOrDefault();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // Not the result the build writes: no assembly is named.
        }

        return (targetPath, installed);
    }

    // Each file the build read, by its full path, as the hash of its content when it read it, but those under the folders
    // outside the library's inputs. None when it left no archive, or one whose paths do not name the project it built.
    private static Dictionary<string, string>? Recorded(string archive, string project, List<string> outside)
    {
        try
        {
            using var zip = ZipFile.OpenRead(archive);
            var read = new Dictionary<string, string>(PluginSources.PathComparer);
            foreach (var entry in zip.Entries)
            {
                if (FromArchive(entry.FullName) is not { } path || outside.Exists(folder => PluginSources.IsWithin(path, folder)))
                    continue;
                using var content = entry.Open();
                read[path] = PluginSources.HashOf(content);
            }

            return read.ContainsKey(project) ? read : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // QUIRK(MSBuild ProjectImportsCollector): an archived file is named by its full path, every separator a backslash and
    // a drive's colon dropped: /home/a.props is \home\a.props, C:\a.props is C\a.props.
    private static string? FromArchive(string name)
    {
        if (!OperatingSystem.IsWindows())
            return name.StartsWith('\\') ? name.Replace('\\', '/') : null;
        if (name.Length > 2 && char.IsAsciiLetter(name[0]) && name[1] == '\\')
            return $"{name[0]}:{name[1..]}";
        return name.StartsWith('\\') ? '\\' + name : null;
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

    // The declared project's own assembly, at the target path its Build target names. The projects it references build into
    // the same output, and its dependencies are copied there too.
    private static string AssemblyIn(string? path, string output)
    {
        // Both sides as the SDK normalizes them, a root such as ./dydo included.
        return path != null && SamePath(Path.GetDirectoryName(Path.GetFullPath(path))!, output) && File.Exists(path)
            ? Path.GetFileName(path)
            : throw new HookFailedException($"dotnet build named no assembly of the library in its output folder {output}");
    }

    private static bool SamePath(string first, string second) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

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

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A later build's log replaces nothing of it; the state folder keeps it.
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
