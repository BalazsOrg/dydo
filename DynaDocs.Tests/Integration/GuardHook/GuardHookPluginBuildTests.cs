namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;

/// <summary>
/// What a C# library's build takes in and where it lands (DR 075 §8, DYD-2519 items 2 and 3): every file MSBuild read
/// for it is one of its inputs, wherever it lies and in whatever language, a dydo root written <c>./dydo</c> holds its
/// builds, and a build that finishes after its call has gone stays recorded for the next daemon.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookPluginBuildTests : GuardHookPluginCaseBase
{
    // A hook class that answers with what a class of the shared project it references says.
    private const string Shared = """
        namespace Fixture;

        public sealed class Shared
        {
            public static string Answer(string payload) => "{\"severity\":\"notice\",\"message\":\"the shared project says " + SharedCode.Says.What() + "\"}";
        }
        """;

    [Fact]
    [Trait("Job", "contract: DYD-2519 item 2 and DYD-2591 B5, the library's inputs are the files MSBuild read for its build: an edit to a project referenced through a property from a props file in the hook folder, to the props a transitive VB dependency outside the guarded root inherits, or to that dependency's VB source, and a new source beside the referenced project's, is built and loaded on a later call")]
    public async Task AnEditToAnyFileItsBuildRead_OrANewSourceBesideOne_IsBuiltAndLoaded()
    {
        await InitProjectAsync("none");
        var outside = Path.Combine(HostScratch, "outside");
        WriteFile(Path.Combine(outside, "Directory.Build.props"), Versioned(1));
        WriteFile(Path.Combine(outside, "basic", "Basic.vbproj"),
            $"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>{TargetFramework}</TargetFramework><RootNamespace>Basic</RootNamespace></PropertyGroup></Project>""");
        WriteFile(Path.Combine(outside, "basic", "Speaker.vb"), Speaker("vb"));
        WriteFile("shared/SharedCode.csproj", ProjectFile($"""  <ItemGroup><ProjectReference Include="{outside}/basic/Basic.vbproj" /></ItemGroup>"""));
        WriteFile("shared/Says.cs", Says("A"));
        WriteFile("hooks/common/Directory.Build.props",
            """<Project><ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)../../shared/SharedCode.csproj" /></ItemGroup></Project>""");
        WriteLibrary(Shared);
        DeclarePlugin("shared", "Fixture.Shared");
        using var daemon = StartDaemon();

        Assert.Equal("NOTICE: the shared project says A, vb 1", Context(await AskAsync(daemon, "echo hi"), Pre));
        EditFile("shared/Says.cs", Says("B"));
        Assert.Equal("NOTICE: the shared project says B, vb 1", Context(await AskAsync(daemon, "echo hi"), Pre));
        EditFile(Path.Combine(outside, "Directory.Build.props"), Versioned(2));
        Assert.Equal("NOTICE: the shared project says B, vb 2", Context(await AskAsync(daemon, "echo hi"), Pre));
        EditFile(Path.Combine(outside, "basic", "Speaker.vb"), Speaker("basic"));
        Assert.Equal("NOTICE: the shared project says B, basic 2", Context(await AskAsync(daemon, "echo hi"), Pre));
        WriteFile("shared/Extra.cs", "namespace SharedCode;\n\ninternal sealed class ExtraOne\n{\n}\n");

        Assert.Equal("NOTICE: the shared project says B, basic 2, ExtraOne", Context(await AskAsync(daemon, "echo hi"), Pre));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-2591 B5, a file edited while a build runs, after the build read it, is built again before the library answers, whether the build was the first to read it or it had been read before")]
    public async Task AFileEditedWhileItsLibraryBuilds_IsBuiltAgainBeforeTheLibraryAnswers()
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "the build is held by a POSIX sh step");
        await InitProjectAsync("none");
        WriteFile("shared/SharedCode.csproj", ProjectFile());
        WriteFile("shared/Says.cs", Plain("A"));
        // Once the library is compiled, a build started while the project holds a file named hold waits for one named go.
        WriteLibrary(Shared, project: """
              <ItemGroup><ProjectReference Include="../../shared/SharedCode.csproj" /></ItemGroup>
              <Target Name="Hold" AfterTargets="CoreCompile" Condition="Exists('../../hold')">
                <Exec Command="rm ../../hold &amp;&amp; touch ../../held &amp;&amp; while [ ! -f ../../go ]; do sleep 0.05; done &amp;&amp; rm ../../go ../../held" />
              </Target>
            """);
        DeclarePlugin("shared", "Fixture.Shared");
        using var daemon = StartDaemon();

        // The first build is the first to read shared/Says.cs.
        Assert.Equal("NOTICE: the shared project says B", await AskWhileHeldAsync(daemon, () => EditFile("shared/Says.cs", Plain("B"))));
        EditFile("shared/Says.cs", Plain("C"));

        // This build read it before.
        Assert.Equal("NOTICE: the shared project says D", await AskWhileHeldAsync(daemon, () => EditFile("shared/Says.cs", Plain("D"))));
    }

    [Fact]
    [Trait("Job", "trap: DYD-2548, a library builds and loads under a dydo root written ./dydo, whose build output the SDK names in its normalized form")]
    public async Task ALibrary_BuildsAndLoads_UnderADydoRootWrittenWithADot()
    {
        await InitProjectAsync("none");
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["structure"]!["root"] = "./dydo";
        WriteFile("dydo.json", config.ToJsonString());
        WriteLibrary(Speaks);
        DeclarePlugin("speaks", "Fixture.Speaks");
        using var daemon = StartDaemon();

        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskAsync(daemon, "say notice"), Pre));
    }

    [Fact]
    [Trait("Job", "contract: DYD-2519 item 3, a build that finishes after its call went on with the building notice is recorded at once, so after the daemon's idle exit the next daemon serves it within a short budget, with no build")]
    public async Task ABuildFinishedAfterItsCall_ServesTheNextDaemon_WithoutAnotherBuild()
    {
        await InitProjectAsync("none");
        // The build marks its end in the project, outside the library's inputs.
        WriteLibrary(Speaks, project: """
              <Target Name="MarkBuilt" AfterTargets="Build">
                <Touch Files="$(MSBuildProjectDirectory)/../../built" AlwaysCreate="true" />
              </Target>
            """);
        DeclarePlugin("speaks", "Fixture.Speaks", timeout: 0.1);
        var built = Path.Combine(TestDir, "built");

        using (var daemon = StartDaemon("--idle-seconds", "20"))
        {
            Assert.StartsWith("NOTICE: hook common/speaks is waiting for its C# library", Context(await AskAsync(daemon, "say notice"), Pre));
            Assert.True(SpinWait.SpinUntil(() => File.Exists(built), TimeSpan.FromSeconds(60)), "the build never finished");
            Assert.True(daemon.WaitForExit(TimeSpan.FromSeconds(60)), $"the daemon outlived its idle spell:\n{daemon.Log}");
        }

        File.Delete(built);
        using var next = StartDaemon();
        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskAsync(next, "say notice"), Pre));
        Assert.False(File.Exists(built), "the next daemon built the library again");
    }

    // A call made while the first build it starts is held once its library is compiled; edit runs while it is held.
    private async Task<string?> AskWhileHeldAsync(GuardDaemonProcess daemon, Action edit)
    {
        WriteFile("hold", "");
        var asking = AskAsync(daemon, "echo hi");
        Assert.True(SpinWait.SpinUntil(() => File.Exists(Path.Combine(TestDir, "held")), TimeSpan.FromSeconds(60)), "the build never reached its hold");
        edit();
        WriteFile("go", "");
        return Context(await asking, Pre);
    }

    private static string Plain(string what) =>
        $"namespace SharedCode;\n\npublic static class Says\n{{\n    public static string What() => \"{what}\";\n}}\n";

    // A class that says what, what the VB project it references says, and the name of each Extra class beside it.
    private static string Says(string what) => $$"""
        namespace SharedCode;

        public static class Says
        {
            public static string What() => string.Join(", ", new[] { "{{what}}", Basic.Speaker.What() }
                .Concat(typeof(Says).Assembly.GetTypes().Select(type => type.Name).Where(name => name.StartsWith("Extra")).Order()));
        }
        """;

    // A VB module that says what, with its assembly's major version.
    private static string Speaker(string what) => $"""
        Public Module Speaker
            Public Function What() As String
                Return "{what} " & System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.Major.ToString()
            End Function
        End Module
        """;

    private static string Versioned(int major) => $"<Project><PropertyGroup><Version>{major}.0.0</Version></PropertyGroup></Project>";
}
