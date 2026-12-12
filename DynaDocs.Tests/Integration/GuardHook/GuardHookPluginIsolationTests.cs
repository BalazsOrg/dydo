namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using DynaDocs.Services.GuardClient;

/// <summary>
/// A C# plugin runs inside the guard's process, and what it does to that process stays its own (DR 075 §7, DYD-2549):
/// the hooks after it, plugins and process hooks alike, meet the call's own environment and directory, and the host's
/// answer carries nothing the plugin wrote. That holds for a plugin that throws. One that runs past its budget may still
/// spoil the process while later hooks run, so no other plugin of the call runs after it, each skipped with a notice;
/// the process hooks after it still run, from the call's own environment, their programs found from the call's own
/// PATH and directory alone, and the daemon retires. The process hooks here are POSIX sh scripts.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookPluginIsolationTests : GuardHookPluginCaseBase
{
    private const string CallsOwn = "this call's environment";
    private const string Broken = "NOTICE: hook {0} is broken, so the guard skipped it: ";

    // Hook classes that spoil the process: its environment, PATH included, which they point at spoiled-path in the call's
    // directory, its directory and its console. SpoilsLate does so only once a later hook has started, after its budget ran
    // out, and then signals that it has. ReadsAfterSpoil starts it and reads the process only once it is spoiled: a plugin
    // whose run the late spoil overlaps.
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
                Spoiler.Spoil(Environment.CurrentDirectory);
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
                Spoiler.Spoil(here);
                File.WriteAllText(Path.Combine(here, "spoiled"), "");
                Thread.Sleep(Timeout.Infinite);
                return null;
            }
        }

        public sealed class ReadsAfterSpoil
        {
            public string? Answer(string payload)
            {
                var here = Environment.CurrentDirectory;
                File.WriteAllText(Path.Combine(here, "go"), "");
                while (!File.Exists(Path.Combine(here, "spoiled")))
                    Thread.Sleep(10);
                return "{\"severity\":\"notice\",\"message\":\"read in " + Environment.CurrentDirectory + " for "
                    + Environment.GetEnvironmentVariable("DYDO_PLUGIN_PROBE") + "\"}";
            }
        }

        internal static class Spoiler
        {
            public static void Spoil(string here)
            {
                Environment.SetEnvironmentVariable("PATH", Path.Combine(here, "spoiled-path"));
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
    [Trait("Job", "trap: DYD-2549, DYD-2574 and DYD-2591 B2, a plugin that runs past its budget and then spoils the process, its PATH and directory included, while a later plugin would run reaches no later hook: no other plugin of the call runs, each skipped with a notice, the process hooks after it run from the call's own environment, a program found on the call's own PATH, a relative folder of it read from the call's directory, and one only the spoiled PATH holds is a broken hook, and the answer is intact; its work counts as left running, so the daemon retires")]
    public async Task APluginThatSpoilsTheProcessPastItsBudget_StopsTheCallsOtherPlugins_AndReachesNoProcessHookNorTheAnswer()
    {
        await InitProjectAsync("none");
        var elsewhere = Spoilable();
        DeclarePlugin("0-ready", "Fixture.Ready", events: Pre + "," + Post);
        DeclarePlugin("a-late", "Fixture.SpoilsLate", timeout: 0.5);
        DeclarePlugin("b-reads", "Fixture.ReadsAfterSpoil", timeout: 10);
        DeclareHook("c-trigger", "touch go\nwhile [ ! -f spoiled ]; do sleep 0.01; done", timeout: 10);
        DeclareHook("d-process", ReportsItsPlace);
        DeclareProgram("e-tools", Path.Combine(TestDir, "tools"), "reporter", "notice", "reporter ran in $(pwd)");
        DeclareProgram("f-live", Path.Combine(elsewhere, "spoiled-path"), "live-only", "block", "live-only ran from the PATH a plugin left");
        DeclareRun("g-relative", "tools/reporter");
        using var daemon = StartDaemon();
        using var probe = WithProbe(CallsOwn);
        // Built on this process's PATH, which holds dotnet.
        Assert.Equal("NOTICE: ready", Context(await AskAsync(daemon, "where", Post, elsewhere), Post));

        GuardReply reply;
        // The call runs in this process's directory, the case's project.
        using (WithVariable("PATH", string.Join(Path.PathSeparator, "tools", "/usr/bin")))
            reply = await SendAsync(daemon, "where", cwd: elsewhere);

        AssertAnswer(Answer(reply),
            "NOTICE: ready",
            string.Format(Broken, "common/a-late") + "it ran past its 0.5 s budget, so the guard stopped waiting for it",
            "NOTICE: hook common/b-reads was skipped: C# plugin common/a-late ran past its budget in this call and may still be running, so no other plugin runs beside it",
            $"NOTICE: process hook in {elsewhere} for {CallsOwn}",
            $"NOTICE: reporter ran in {elsewhere}",
            string.Format(Broken, "common/f-live") + "it could not start: no folder of the call's PATH holds live-only",
            $"NOTICE: reporter ran in {elsewhere}");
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

    // Declares hooks/common/<name>, run by the bare name of a program in folder that answers severity with message, which
    // sh expands.
    private void DeclareProgram(string name, string folder, string program, string severity, string message)
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("the programs are POSIX sh scripts");
        var path = Path.Combine(Directory.CreateDirectory(folder).FullName, program);
        File.WriteAllText(path, $"#!/bin/sh\nprintf '%s' \"{{\\\"severity\\\":\\\"{severity}\\\",\\\"message\\\":\\\"{message}\\\"}}\"\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        DeclareRun(name, program);
    }

    // Declares hooks/common/<name>, run by program, on PreToolUse.
    private void DeclareRun(string name, string program) =>
        WriteFile($"hooks/common/{name}.hook.json", new JsonObject { ["run"] = new JsonArray(program), ["events"] = new JsonArray(Pre) }.ToJsonString());

    // The whole answer: exactly these notices as context, and on stderr, which nothing else reached.
    private static void AssertAnswer(CommandResult result, params string[] notices)
    {
        Assert.Equal(string.Join("\n", notices), Context(result, Pre));
        Assert.Equal(string.Concat(notices.Select(notice => notice + Environment.NewLine)), result.Stderr);
    }
}
