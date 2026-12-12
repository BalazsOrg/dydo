namespace DynaDocs.Tests.Integration.GuardHook;

using System.Diagnostics;

/// <summary>
/// A project's C# hooks (DR 075 §5, §8, DYD-2519): the guard daemon builds a hook folder's class library when its
/// sources are newer, loads it, and dispatches its hooks as every other hook; a call never waits on a build past its
/// hook's budget, and a build never retires the daemon.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookPluginTests : GuardHookPluginCaseBase
{

    [Fact]
    [Trait("Job", "contract: DR 075 §5, §8 and DYD-2519 items 1, 4 and 5, a plugin's block, warn and notice reach the agent on both events as a process hook's do, and it runs in the call's directory and environment; trap: what it prints never reaches the host's answer")]
    public async Task APlugin_AnswersOnBothEvents_InTheCallsDirectoryAndEnvironment()
    {
        await InitProjectAsync("none");
        WriteLibrary(Speaks);
        DeclarePlugin("speaks", "Fixture.Speaks", events: Pre + "," + Post);
        var elsewhere = Directory.CreateDirectory(Path.Combine(TestDir, "elsewhere")).FullName;
        using var daemon = StartDaemon();
        var probe = Environment.GetEnvironmentVariable("DYDO_PLUGIN_PROBE");
        Environment.SetEnvironmentVariable("DYDO_PLUGIN_PROBE", "this call's environment");
        try
        {
            Assert.Equal("BLOCKED: plugin says block on PreToolUse", (await AskAsync(daemon, "say block")).AssertPreToolUseDenied());
            Assert.Equal("WARNING: plugin says warn on PreToolUse\n" + WarnRetryHint, (await AskAsync(daemon, "say warn")).AssertPreToolUseDenied());
            Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskAsync(daemon, "say notice"), Pre));
            Assert.Null(Context(await AskAsync(daemon, "say nothing"), Pre));
            Assert.Equal("BLOCKED: plugin says block on PostToolUse", Context(await AskAsync(daemon, "say block", Post), Post));
            Assert.Equal("WARNING: plugin says warn on PostToolUse", Context(await AskAsync(daemon, "say warn", Post), Post));
            Assert.Equal("NOTICE: plugin says notice on PostToolUse", Context(await AskAsync(daemon, "say notice", Post), Post));
            Assert.Equal($"NOTICE: PreToolUse in {elsewhere} for this call's environment",
                Context(await AskAsync(daemon, "where", cwd: elsewhere), Pre));
        }
        finally
        {
            Environment.SetEnvironmentVariable("DYDO_PLUGIN_PROBE", probe);
        }
    }

    [Fact]
    [Trait("Job", "contract: DYD-2519 items 2 and 4, an edit is built and loaded on a later call, unloading the build before it, an untouched library is neither built nor loaded again, and no build writes into the hook's folder")]
    public async Task AnEditedLibrary_IsRebuiltAndReloaded_AndAnUntouchedOneIsNot()
    {
        await InitProjectAsync("none");
        WriteLibrary(Counts("v1"));
        DeclarePlugin("counts", "Fixture.Counts");
        using var daemon = StartDaemon();

        Assert.Equal("NOTICE: v1 call 1", Context(await AskAsync(daemon, "echo hi"), Pre));
        Assert.Equal("NOTICE: v1 call 2", Context(await AskAsync(daemon, "echo hi"), Pre));
        Assert.False(File.Exists(Path.Combine(TestDir, "v1-unloaded")), "the build in use was unloaded");
        EditLibrary(Counts("v2"));

        Assert.Equal("NOTICE: v2 call 1", Context(await AskAsync(daemon, "echo hi"), Pre));
        Assert.True(File.Exists(Path.Combine(TestDir, "v1-unloaded")), "the build before the edit was never unloaded");
        Assert.Equal("NOTICE: v2 call 2", Context(await AskAsync(daemon, "echo hi"), Pre));
        Assert.Equal(["Hooks.cs", "Hooks.csproj", "counts.hook.json", "nuget.config"],
            Directory.GetFileSystemEntries(Path.Combine(TestDir, "hooks", "common")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Job", "contract: DYD-2519 item 3, a call waits for a build no longer than its hook's budget, the hook is skipped with a notice naming the library while it builds, the finished build serves the next call, and the build retires no daemon")]
    public async Task WhileItsLibraryBuilds_AHookIsSkippedWithANotice_AndTheBuildServesTheNextCall()
    {
        await InitProjectAsync("none");
        WriteLibrary(Speaks);
        DeclarePlugin("speaks", "Fixture.Speaks", timeout: 0.1);
        using var daemon = StartDaemon();

        var first = await SendAsync(daemon, "say notice");
        Assert.Equal(Waiting("common/speaks"), Context(Answer(first), Pre));
        Assert.False(first.Retiring, "a build retired the daemon");
        DeclarePlugin("speaks", "Fixture.Speaks", timeout: BuildBudget);

        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskAsync(daemon, "say notice"), Pre));
    }

    [Fact]
    [Trait("Job", "contract: DYD-2551, a Directory.Build.props that the SDK imports from above the hook folder, created where no build read one or edited after, is built and loaded on a later call")]
    public async Task ADirectoryBuildPropsAboveTheLibrary_CreatedOrEdited_IsBuiltAndLoaded()
    {
        await InitProjectAsync("none");
        WriteLibrary(Rooted);
        DeclarePlugin("rooted", "Fixture.Rooted");
        using var daemon = StartDaemon();

        Assert.Equal("NOTICE: the root says nothing", Context(await AskAsync(daemon, "echo hi"), Pre));
        WriteFile("Directory.Build.props", DefiningAtTheRoot("FROM_THE_ROOT_A"));
        Assert.Equal("NOTICE: the root says A", Context(await AskAsync(daemon, "echo hi"), Pre));
        EditFile("Directory.Build.props", DefiningAtTheRoot("FROM_THE_ROOT_B"));

        Assert.Equal("NOTICE: the root says B", Context(await AskAsync(daemon, "echo hi"), Pre));
    }

    [Fact]
    [Trait("Job", "contract: DYD-2551, a failed build is built again on a later call, so a cause outside the library's inputs that clears needs no edit")]
    public async Task AFailedBuild_IsBuiltAgainOnALaterCall_SoACauseThatClearsNeedsNoEdit()
    {
        await InitProjectAsync("none");
        WriteLibrary(Speaks, project: """  <ItemGroup><EmbeddedResource Include="greeting.txt" /></ItemGroup>""");
        DeclarePlugin("speaks", "Fixture.Speaks");
        using var daemon = StartDaemon();

        var missing = Context(await AskAsync(daemon, "say notice"), Pre);
        // A text file is no input of the library's fingerprint: its sources stay as they were.
        WriteFile("hooks/common/greeting.txt", "hello");

        Assert.StartsWith("NOTICE: hook common/speaks is broken, so the guard skipped it: its C# library hooks/common/Hooks.csproj failed to build: ", missing);
        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskAsync(daemon, "say notice"), Pre));
    }

    [Fact]
    [Trait("Job", "trap: DYD-2548, a library with an ordinary ProjectReference, whose referenced project builds into the same output, loads its own assembly, and the referenced one beside it")]
    public async Task ALibraryReferencingAnotherProject_LoadsItsOwnAssembly()
    {
        await InitProjectAsync("none");
        WriteLibrary(Helped, project: """
              <ItemGroup>
                <Compile Remove="Helper/**" />
                <ProjectReference Include="Helper/Helper.csproj" />
              </ItemGroup>
            """);
        WriteFile("hooks/common/Helper/Helper.csproj", ProjectFile());
        WriteFile("hooks/common/Helper/Help.cs", "namespace Helper;\n\npublic static class Help\n{\n    public static string Say() => \"helped\";\n}\n");
        DeclarePlugin("helped", "Fixture.Helped");
        using var daemon = StartDaemon();

        Assert.Equal("NOTICE: helped by the referenced project", Context(await AskAsync(daemon, "echo hi"), Pre));
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2519 item 3, a failed build is a broken hook whose notice carries the first compiler error on every call until a fix builds")]
    public async Task ACompileError_IsInTheNoticeOnEveryCall_UntilItIsFixed()
    {
        await InitProjectAsync("none");
        const string Unfinished = "    public string? Answer(string payload) => null";
        WriteLibrary($"namespace Fixture;\n\npublic sealed class Speaks\n{{\n{Unfinished}\n}}\n");
        DeclarePlugin("speaks", "Fixture.Speaks");
        using var daemon = StartDaemon();
        var broken = "NOTICE: hook common/speaks is broken, so the guard skipped it: its C# library hooks/common/Hooks.csproj failed to build: "
            + $"hooks/common/Hooks.cs(5,{Unfinished.Length + 1}): error CS1002: ; expected";

        Assert.Equal(broken, Context(await AskAsync(daemon, "say notice"), Pre));
        Assert.Equal(broken, Context(await AskAsync(daemon, "say notice"), Pre));
        EditLibrary(Speaks);

        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskAsync(daemon, "say notice"), Pre));
    }

    [SkippableFact]
    [Trait("Job", "contract: DYD-2519 items 2 and 3, two calls never build one library at once, a call waits for a build at most one hook's budget however many of its hooks wait on it, and the daemon's idle exit holds while a build runs, which it stops with every process the build started")]
    public async Task OneBuildAtATime_WaitedForOncePerCall_AndStoppedByTheDaemonsIdleExit()
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "the lingering build step and the process listing are Linux's");
        await InitProjectAsync("none");
        // Long past the case, so only the daemon's stop ends it in time.
        var marker = $"120.{Random.Shared.Next(100_000, 999_999)}";
        WriteLibrary(Speaks, project: $"""
              <Target Name="Linger" BeforeTargets="CoreCompile">
                <Exec Command="sleep {marker}" />
              </Target>
            """);
        DeclarePlugin("a-speaks", "Fixture.Speaks", timeout: 4);
        DeclarePlugin("b-speaks", "Fixture.Speaks", timeout: 4);
        using var daemon = StartDaemon("--idle-seconds", "15");

        foreach (var call in new[] { "first", "second" })
        {
            var started = Stopwatch.GetTimestamp();
            Assert.Equal(Waiting("common/a-speaks") + "\n" + Waiting("common/b-speaks"), Context(await AskAsync(daemon, "say notice"), Pre));
            var took = Stopwatch.GetElapsedTime(started);
            Assert.True(took < TimeSpan.FromSeconds(6), $"the {call} call waited {took} for one build, past one hook's 4 s budget");
        }

        var most = 0;
        var until = Stopwatch.GetTimestamp() + (Stopwatch.Frequency * 60);
        while (!daemon.WaitForExit(TimeSpan.FromMilliseconds(200)))
        {
            most = Math.Max(most, Lingering(marker).Count);
            Assert.True(Stopwatch.GetTimestamp() < until, $"the daemon outlived its idle spell:\n{daemon.Log}");
        }

        Assert.True(most > 0, "the build never reached its lingering step before the daemon's idle exit");
        Assert.True(most == 1, $"{most} builds of one library ran at once");
        Assert.True(SpinWait.SpinUntil(() => Lingering(marker).Count == 0, TimeSpan.FromSeconds(10)), "the build outlived the daemon");
    }

    // A hook class that answers which constant the Directory.Build.props at the project root defines.
    private const string Rooted = """
        namespace Fixture;

        public sealed class Rooted
        {
        #if FROM_THE_ROOT_A
            private const string Root = "A";
        #elif FROM_THE_ROOT_B
            private const string Root = "B";
        #else
            private const string Root = "nothing";
        #endif

            public static string Answer(string payload) => "{\"severity\":\"notice\",\"message\":\"the root says " + Root + "\"}";
        }
        """;

    // A hook class that answers with what a class of the project it references says.
    private const string Helped = """
        namespace Fixture;

        public sealed class Helped
        {
            public static string Answer(string payload) => "{\"severity\":\"notice\",\"message\":\"" + Helper.Help.Say() + " by the referenced project\"}";
        }
        """;

    private static string DefiningAtTheRoot(string constant) =>
        $"<Project><PropertyGroup><DefineConstants>$(DefineConstants);{constant}</DefineConstants></PropertyGroup></Project>";

    private static string Waiting(string hook) =>
        $"NOTICE: hook {hook} is waiting for its C# library hooks/common/Hooks.csproj to build, so the guard skipped it; it runs from the first call after the build";

    // A hook class that answers a notice of its version and the calls this instance has answered, and leaves
    // <version>-unloaded in the call's directory once its build is unloaded.
    private static string Counts(string version) => $$"""
        namespace Fixture;

        using System.Runtime.Loader;

        public sealed class Counts
        {
            private readonly string _unloaded = Path.Combine(Environment.CurrentDirectory, "{{version}}-unloaded");
            private int _calls;

            public Counts() =>
                AssemblyLoadContext.GetLoadContext(typeof(Counts).Assembly)!.Unloading += _ => File.WriteAllText(_unloaded, "");

            public string Answer(string payload) => "{\"severity\":\"notice\",\"message\":\"{{version}} call " + ++_calls + "\"}";
        }
        """;

    // The processes running the build's lingering step, by the unique length it sleeps.
    private static List<int> Lingering(string marker) =>
        [.. Directory.GetDirectories("/proc")
            .Select(Path.GetFileName)
            .Where(name => int.TryParse(name, out _))
            .Where(pid => ReadCommandLine(pid!) == "sleep\0" + marker + "\0")
            .Select(pid => int.Parse(pid!))];

    private static string? ReadCommandLine(string pid)
    {
        try
        {
            return File.ReadAllText($"/proc/{pid}/cmdline");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
