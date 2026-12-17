namespace DynaDocs.Tests.Workflow;

using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Xml.Linq;
using DynaDocs.Tests.Integration.GuardHook;

// `dotnet pack` of the tool from source, as the 3.6.0 changelog's Install from source runs it, on a copy of
// DynaDocs.csproj with its real packaging and viewer items and a one-line app. The spawned SDK gets only the
// environment named below, and the fixture holds its own MSBuild, NuGet and SDK settings, so nothing above
// the temp folder or in the caller's environment decides a row.
public sealed class ViewerPackTests : IDisposable
{
    // The viewer build instructions, as the changelog's Install from source gives them.
    private const string InstallViewer = "pnpm -C viewer install --frozen-lockfile";
    private const string BuildViewer = "pnpm -C viewer run build";
    private const string IndexHtml = "<!doctype html><title>fixture viewer</title><script src=\"/assets/app.js\"></script>";
    private const string AppJs = "console.log('fixture viewer bundle');";
    private static readonly Lazy<string> Dotnet = new(LocateDotnet);
    private static readonly Lazy<string> SdkVersion = new(() => Version(RepositoryFiles.Locate("DynaDocs.csproj")));
    private static readonly Lazy<string> PackageFolder = new(RestoredPackageFolder);
    private readonly string _root = FixtureRoot.CreateFolder("dydo-viewer-pack-");
    private readonly string _project;

    public ViewerPackTests()
    {
        // xUnit disposes no instance whose constructor threw, so a failed setup removes its own folder.
        try
        {
            _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
            WriteProject();
            Succeeds("restore");
        }
        catch
        {
            TestDirectory.Delete(_root);
            throw;
        }
    }

    public void Dispose() => TestDirectory.Delete(_root);

    [Theory]
    [Trait("Job", "contract: 3.6.0 changelog (DYD-687), packing the tool from source without a built viewer fails with the viewer build instructions and writes no package")]
    [InlineData("no viewer/dist")]
    [InlineData("an empty viewer/dist")]
    [InlineData("a viewer/dist without index.html")]
    public void Pack_WithoutABuiltViewer_FailsWithTheBuildInstructions(string dist)
    {
        if (dist != "no viewer/dist")
            Directory.CreateDirectory(Path.Combine(_project, "viewer", "dist"));
        if (dist == "a viewer/dist without index.html")
            Write(Path.Combine("viewer", "dist", "assets", "app.js"), AppJs);

        var (exitCode, output) = Run("pack", "--no-restore");

        AssertRefused(exitCode, output);
    }

    // Pack publishes before it packs unless the project is not publishable; then the build output is the only
    // assembly to check.
    [Theory]
    [Trait("Job", "trap: DYD-687, pack --no-build shipped an assembly built before the viewer existed")]
    [InlineData(true)]
    [InlineData(false)]
    public void PackNoBuild_OfAnAssemblyBuiltBeforeTheViewer_FailsWithTheBuildInstructions(bool publishable)
    {
        Succeeds("build", "--no-restore");
        WriteViewer();

        var (exitCode, output) = Run("pack", "--no-restore", "--no-build", $"-p:IsPublishable={publishable}");

        AssertRefused(exitCode, output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-687, pack --no-build shipped a viewerless publish output beside a build output that had the viewer")]
    public void PackNoBuild_OfAViewerlessPublishOutput_FailsWithTheBuildInstructions()
    {
        Succeeds("build", "--no-restore");
        var output = Path.Combine(_project, "bin", "Release", "net10.0");
        var publish = Directory.CreateDirectory(Path.Combine(output, "publish")).FullName;
        File.Copy(Path.Combine(output, "dydo.dll"), Path.Combine(publish, "dydo.dll"));
        WriteViewer();
        Succeeds("build", "--no-restore");

        var (exitCode, message) = Run("pack", "--no-restore", "--no-build", "-p:IsPublishable=false");

        AssertRefused(exitCode, message);
    }

    [Theory]
    [Trait("Job", "contract: 3.6.0 changelog (DYD-687) and dydo-commands-linear (dydo map), a viewer built before packing is embedded in the packed tool, with and without --no-build")]
    [InlineData(false)]
    [InlineData(true)]
    public void Pack_WithABuiltViewer_EmbedsEveryBundleFileInTheTool(bool noBuild)
    {
        WriteViewer();
        if (noBuild)
            Succeeds("build", "--no-restore");

        Succeeds(noBuild ? ["pack", "--no-restore", "--no-build"] : ["pack", "--no-restore"]);

        var package = Assert.Single(Directory.GetFiles(_project, "*.nupkg", SearchOption.AllDirectories));
        var embedded = EmbeddedResources(package);
        Assert.Contains(IndexHtml, embedded);
        Assert.Contains(AppJs, embedded);
    }

    private void AssertRefused(int exitCode, string output)
    {
        Assert.NotEqual(0, exitCode);
        Assert.Contains(InstallViewer, output, StringComparison.Ordinal);
        Assert.Contains(BuildViewer, output, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_project, "*.nupkg", SearchOption.AllDirectories));
    }

    // Every manifest resource of the tool's assembly in the package, as text; loaded, never run.
    private static List<string> EmbeddedResources(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        var tool = Assert.Single(archive.Entries, entry => entry.FullName.StartsWith("tools/", StringComparison.Ordinal)
            && entry.Name == "dydo.dll");
        using var bytes = new MemoryStream();
        using (var stream = tool.Open())
            stream.CopyTo(bytes);
        bytes.Position = 0;
        var context = new AssemblyLoadContext("viewer-pack", isCollectible: true);
        try
        {
            var assembly = context.LoadFromStream(bytes);
            return assembly.GetManifestResourceNames().Select(name =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
                return reader.ReadToEnd();
            }).ToList();
        }
        finally
        {
            context.Unload();
        }
    }

    // The real packaging configuration and viewer items, with no dependency, statechart payload or readme.
    private void WriteProject()
    {
        var source = RepositoryFiles.Locate("DynaDocs.csproj");
        var project = XDocument.Load(source);
        project.Root!.Elements("ItemGroup")
            .Where(group => !group.Elements("EmbeddedResource").Any(item =>
                ((string?)item.Attribute("Include"))?.StartsWith("viewer\\", StringComparison.Ordinal) == true))
            .Remove();
        project.Root.Elements("Import")
            .Where(import => (string?)import.Attribute("Project") == "Resources/Statechart/payload.items.props").Remove();
        foreach (var import in project.Root.Elements("Import"))
            import.SetAttributeValue("Project", Path.Combine(Path.GetDirectoryName(source)!, (string)import.Attribute("Project")!));
        project.Root.Elements("Target").Where(target => (string?)target.Attribute("Name") == "ValidateStatechartPayload").Remove();
        project.Descendants("PackageReadmeFile").Remove();
        project.Descendants("PublishAot").Single().Value = "false";
        project.Save(Path.Combine(_project, "DynaDocs.csproj"));
        Write("Program.cs", "System.Console.WriteLine(\"pack fixture\");");
        // These stop MSBuild's, NuGet's and the SDK resolver's walk up from the fixture; the cleared sources leave
        // restore only the packages folder, so it never reaches a feed.
        Write("Directory.Build.props", "<Project />");
        Write("Directory.Build.targets", "<Project />");
        Write("Directory.Packages.props", "<Project />");
        Write("NuGet.Config", "<configuration><packageSources><clear /></packageSources></configuration>");
        Write("global.json", "{\"sdk\":{\"version\":\"" + SdkVersion.Value + "\",\"rollForward\":\"disable\"}}");
    }

    private void WriteViewer()
    {
        Write(Path.Combine("viewer", "dist", "index.html"), IndexHtml);
        Write(Path.Combine("viewer", "dist", "assets", "app.js"), AppJs);
    }

    private void Write(string relative, string text)
    {
        var path = Path.Combine(_project, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private void Succeeds(params string[] arguments)
    {
        var (exitCode, output) = Run(arguments);
        Assert.True(exitCode == 0, output);
    }

    private (int ExitCode, string Output) Run(params string[] arguments)
    {
        var home = Directory.CreateDirectory(Path.Combine(_root, "home")).FullName;
        var start = Start(_project, [.. arguments, "-p:Configuration=Release"]);
        start.Environment["HOME"] = home;
        start.Environment["DOTNET_CLI_HOME"] = home;
        start.Environment["NUGET_PACKAGES"] = PackageFolder.Value;
        start.Environment["TMPDIR"] = Directory.CreateDirectory(Path.Combine(_root, "tmp")).FullName;
        return Finish(start);
    }

    // Only these variables reach the SDK: MSBuild reads every environment variable as a property.
    private static ProcessStartInfo Start(string directory, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(Dotnet.Value)
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        start.Environment.Clear();
        start.Environment["PATH"] = Path.GetDirectoryName(Dotnet.Value)!;
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["UseSharedCompilation"] = "false";
        return start;
    }

    private static (int ExitCode, string Output) Finish(ProcessStartInfo start)
    {
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.Result + stderr.Result);
    }

    // The SDK this suite builds with, as `dotnet --version` reports it beside the repository's project.
    private static string Version(string project)
    {
        var (exitCode, output) = Finish(Start(Path.GetDirectoryName(project)!, ["--version"]));
        Assert.True(exitCode == 0, output);
        return output.Trim();
    }

    // The packages folder this suite's own restore used, which already holds every package the fixture needs,
    // so the fixture's restore finds them all and downloads or extracts nothing.
    private static string RestoredPackageFolder()
    {
        var assets = RepositoryFiles.Locate("DynaDocs.Tests", "obj", "project.assets.json");
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(assets));
        return document.RootElement.GetProperty("packageFolders").EnumerateObject().First().Name;
    }

    // The muxer of the installation running these tests (<root>/shared/Microsoft.NETCore.App/<version>/), never
    // one PATH names.
    private static string LocateDotnet()
    {
        var name = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        var muxer = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", name));
        return File.Exists(muxer) ? muxer : throw new InvalidOperationException($"No {name} at {muxer}.");
    }
}
