namespace DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A C# plugin runs inside the guard's process, and what it does to that process stays its own (DR 075 §7, DYD-2549):
/// the hooks after it, plugins and process hooks alike, meet the call's own environment and directory, and the host's
/// answer carries nothing the plugin wrote. That holds for a plugin that throws, and for one that spoils the process
/// after running past its budget, which also retires the daemon. The process hooks here are POSIX sh scripts.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookPluginIsolationTests : GuardHookPluginCaseBase
{
    private const string CallsOwn = "this call's environment";
    private const string Broken = "NOTICE: hook {0} is broken, so the guard skipped it: ";

    // Hook classes that spoil the process: its environment, its directory and its console. SpoilsLate does so only once a
    // later hook has started, after its budget ran out, and then signals that it has.
    private const string Spoilers = """
        namespace Fixture;

        public sealed class Ready
        {
            public static string Answer(string payload) => "{\"severity\":\"notice\",\"message\":\"ready\"}";
        }

        public sealed class Spoils
        {
            public string? Answer(string payload)
            {
                Spoiler.Spoil();
                throw new InvalidOperationException("spoiled");
            }
        }

        public sealed class SpoilsLate
        {
            public string? Answer(string payload)
            {
                var here = Environment.CurrentDirectory;
                while (!File.Exists(Path.Combine(here, "go")))
                    Thread.Sleep(10);
                Spoiler.Spoil();
                File.WriteAllText(Path.Combine(here, "spoiled"), "");
                Thread.Sleep(Timeout.Infinite);
                return null;
            }
        }

        internal static class Spoiler
        {
            public static void Spoil()
            {
                Environment.SetEnvironmentVariable("DYDO_PLUGIN_PROBE", "a plugin's spoil");
                Environment.CurrentDirectory = Path.GetTempPath();
                Console.Write("spoiled stdout");
                Console.Error.Write("spoiled stderr");
            }
        }
        """;

    // A process hook that says where it runs and what the call's DYDO_PLUGIN_PROBE is.
    private const string ReportsItsPlace =
        "printf '{\"severity\":\"notice\",\"message\":\"process hook in %s for %s\"}' \"$(pwd)\" \"$DYDO_PLUGIN_PROBE\"";

    [SkippableFact]
    [Trait("Job", "trap: DYD-2549, a plugin that changes the environment and directory, writes to the console and throws reaches no later hook, plugin or process, and not the host's answer")]
    public async Task APluginThatSpoilsTheProcessAndThrows_ReachesNoLaterHook_NorTheAnswer()
    {
        await InitProjectAsync("none");
        var elsewhere = Spoilable();
        DeclarePlugin("a-spoils", "Fixture.Spoils");
        DeclarePlugin("b-speaks", "Fixture.Speaks");
        DeclareHook("c-process", ReportsItsPlace);
        using var daemon = StartDaemon();
        using var probe = WithProbe(CallsOwn);

        var result = await AskAsync(daemon, "where", cwd: elsewhere);

        AssertAnswer(result,
            string.Format(Broken, "common/a-spoils") + "it threw InvalidOperationException: spoiled",
            $"NOTICE: PreToolUse in {elsewhere} for {CallsOwn}",
            $"NOTICE: process hook in {elsewhere} for {CallsOwn}");
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-2549, a plugin that runs past its budget and then spoils the process reaches no later hook, plugin or process, and not the host's answer; its work counts as left running, so the daemon retires")]
    public async Task APluginThatSpoilsTheProcessPastItsBudget_ReachesNoLaterHook_NorTheAnswer()
    {
        await InitProjectAsync("none");
        var elsewhere = Spoilable();
        DeclarePlugin("0-ready", "Fixture.Ready");
        DeclarePlugin("a-late", "Fixture.SpoilsLate", timeout: 0.5);
        DeclareHook("b-trigger", "touch go\nwhile [ ! -f spoiled ]; do sleep 0.01; done", timeout: 10);
        DeclareHook("c-process", ReportsItsPlace);
        DeclarePlugin("d-speaks", "Fixture.Speaks");
        using var daemon = StartDaemon();
        using var probe = WithProbe(CallsOwn);

        var reply = await SendAsync(daemon, "where", cwd: elsewhere);

        AssertAnswer(Answer(reply),
            "NOTICE: ready",
            string.Format(Broken, "common/a-late") + "it ran past its 0.5 s budget, so the guard stopped waiting for it",
            $"NOTICE: process hook in {elsewhere} for {CallsOwn}",
            $"NOTICE: PreToolUse in {elsewhere} for {CallsOwn}");
        Assert.True(File.Exists(Path.Combine(elsewhere, "spoiled")), "the late plugin never spoiled the process, so the case proved nothing");
        Assert.True(reply.Retiring, "the daemon kept serving beside a plugin still running");
    }

    // The plugin library, and the directory the call runs in, apart from the guard's own.
    private string Spoilable()
    {
        Skip.If(OperatingSystem.IsWindows(), "the process hooks are POSIX sh scripts");
        WriteLibrary(Speaks);
        WriteFile("hooks/common/Spoilers.cs", Spoilers);
        return Directory.CreateDirectory(Path.Combine(TestDir, "elsewhere")).FullName;
    }

    // The whole answer: exactly these notices as context, and on stderr, which nothing else reached.
    private static void AssertAnswer(CommandResult result, params string[] notices)
    {
        Assert.Equal(string.Join("\n", notices), Context(result, Pre));
        Assert.Equal(string.Concat(notices.Select(notice => notice + Environment.NewLine)), result.Stderr);
    }
}
