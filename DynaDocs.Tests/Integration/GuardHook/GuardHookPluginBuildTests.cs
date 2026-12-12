namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;

/// <summary>
/// What a C# library's build takes in and where it lands (DR 075 §8, DYD-2519 items 2 and 3): a project it references
/// outside the hook folder is one of its inputs, a dydo root written <c>./dydo</c> holds its builds, and a build that
/// finishes after its call has gone stays recorded for the next daemon.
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
    [Trait("Job", "contract: DYD-2519 item 2 and DYD-2551, an edit to a project the library references from outside the hook folder is built and loaded on a later call")]
    public async Task AnEditedProjectReferencedFromOutsideTheHookFolder_IsBuiltAndLoaded()
    {
        await InitProjectAsync("none");
        WriteFile("shared/SharedCode.csproj", ProjectFile());
        WriteFile("shared/Says.cs", Says("A"));
        WriteLibrary(Shared, project: """  <ItemGroup><ProjectReference Include="../../shared/SharedCode.csproj" /></ItemGroup>""");
        DeclarePlugin("shared", "Fixture.Shared");
        using var daemon = StartDaemon();

        Assert.Equal("NOTICE: the shared project says A", Context(await AskAsync(daemon, "echo hi"), Pre));
        EditFile("shared/Says.cs", Says("B"));

        Assert.Equal("NOTICE: the shared project says B", Context(await AskAsync(daemon, "echo hi"), Pre));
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

    private static string Says(string what) =>
        $"namespace SharedCode;\n\npublic static class Says\n{{\n    public static string What() => \"{what}\";\n}}\n";
}
