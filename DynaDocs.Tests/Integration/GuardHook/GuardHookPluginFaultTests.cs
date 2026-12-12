namespace DynaDocs.Tests.Integration.GuardHook;

using System.Diagnostics;
using System.Text.Json.Nodes;
using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// A C# hook that cannot answer fails open, loudly, as every hook does (DR 075 §7, DYD-2519 items 5 and 6): its own
/// notice on every call, and no other hook or safety layer touched. The guard without its daemon loads the last good
/// build and never builds, and a dydo that cannot load code says its plugins need the JIT daemon.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookPluginFaultTests : GuardHookPluginCaseBase
{
    private const string Broken = "NOTICE: hook {0} is broken, so the guard skipped it: ";

    // A build step that leaves no assembly where the library's should be: a build that succeeds and does not load.
    private const string Garbled = """
          <Target Name="Garble" AfterTargets="Build">
            <WriteLinesToFile File="$(OutDir)$(TargetFileName)" Lines="not an assembly" Overwrite="true" />
          </Target>
        """;

    private const string Faults = """
        namespace Fixture;

        public sealed class Fine
        {
            public static string Answer(string payload) => "{\"severity\":\"notice\",\"message\":\"still here\"}";
        }

        public sealed class Throws
        {
            public string? Answer(string payload) => throw new InvalidOperationException("boom");
        }

        public sealed class Unanswering
        {
            public string? Respond(string payload) => null;
        }

        public sealed class Unmakeable(int seed)
        {
            public string? Answer(string payload) => seed.ToString();
        }

        public sealed class Garbled
        {
            public string? Answer(string payload) => "not json";
        }

        public sealed class Hangs
        {
            public string? Answer(string payload)
            {
                Thread.Sleep(Timeout.Infinite);
                return null;
            }
        }
        """;

    [Fact]
    [Trait("Job", "contract: DR 075 §7 and DYD-2519 item 5, a plugin that throws, has no valid entry, answers no JSON or whose build fails to load is a broken hook with its own notice, and every other hook still answers and the safety layers still refuse")]
    public async Task ABrokenPlugin_FailsOpenWithItsOwnNotice_AndTouchesNoOtherHookOrSafetyLayer()
    {
        await InitProjectAsync("none");
        WriteLibrary(Faults);
        DeclarePlugin("a-throws", "Fixture.Throws");
        DeclarePlugin("b-missing", "Fixture.Missing");
        DeclarePlugin("c-unanswering", "Fixture.Unanswering");
        DeclarePlugin("d-unmakeable", "Fixture.Unmakeable");
        DeclarePlugin("e-garbled", "Fixture.Garbled");
        DeclarePlugin("f-fine", "Fixture.Fine");
        WriteLibrary(Faults, "unloadable", Garbled);
        DeclarePlugin("fine", "Fixture.Fine", folder: "unloadable");
        using var daemon = StartDaemon();

        var lines = Context(await AskAsync(daemon, "echo hi"), Pre)!.Split('\n');
        var refusal = (await AskWithPayloadAsync(daemon, Hook("Read", new { file_path = ".env" }))).AssertPreToolUseDenied();

        Assert.Equal(7, lines.Length);
        Assert.Equal(string.Format(Broken, "common/a-throws") + "it threw InvalidOperationException: boom", lines[0]);
        Assert.Equal(string.Format(Broken, "common/b-missing") + "its C# library hooks/common/Hooks.csproj has no public class Fixture.Missing", lines[1]);
        Assert.Equal(string.Format(Broken, "common/c-unanswering") + "Fixture.Unanswering has no public method string? Answer(string payload)", lines[2]);
        Assert.StartsWith(string.Format(Broken, "common/d-unmakeable") + "Fixture.Unmakeable could not be made: MissingMethodException: ", lines[3]);
        Assert.Equal(string.Format(Broken, "common/e-garbled") + "its output is not {\"severity\", \"message\"} JSON: not json", lines[4]);
        Assert.Equal("NOTICE: still here", lines[5]);
        Assert.StartsWith(string.Format(Broken, "unloadable/fine") + "the build of its C# library hooks/unloadable/Hooks.csproj could not be loaded: ", lines[6]);
        Assert.StartsWith(OffLimitsRefusal, refusal);
        Assert.DoesNotContain("NOTICE: hook", refusal);
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §7 and DYD-2519 items 4 and 5, a plugin past its budget fails open with the notice, the hooks before it still answer, and its work, which nothing can stop, retires the daemon")]
    public async Task APluginPastItsBudget_FailsOpen_AndRetiresTheDaemon()
    {
        await InitProjectAsync("none");
        WriteLibrary(Faults);
        DeclarePlugin("a-fine", "Fixture.Fine");
        DeclarePlugin("b-hangs", "Fixture.Hangs", timeout: 0.5);
        using var daemon = StartDaemon();

        var reply = await SendAsync(daemon, "echo hi");

        Assert.Equal("NOTICE: still here\n" + string.Format(Broken, "common/b-hangs") + "it ran past its 0.5 s budget, so the guard stopped waiting for it",
            Context(Answer(reply), Pre));
        Assert.True(reply.Retiring, "the daemon kept serving beside a plugin still running");
        Assert.True(daemon.WaitForExit(TimeSpan.FromSeconds(30)), $"the retiring daemon kept running:\n{daemon.Log}");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2519 item 6 and DYD-2550, the guard without its daemon, as a plain dydo guard and the client's fallback run it, loads the last build that loaded, never a later one that did not, and never builds, whatever the sources are now, even gone")]
    public async Task TheGuardWithoutItsDaemon_LoadsTheLastBuildThatLoaded_AndNeverBuilds()
    {
        await InitProjectAsync("none");
        WriteLibrary(Speaks);
        DeclarePlugin("speaks", "Fixture.Speaks");
        using (var daemon = StartDaemon())
        {
            Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskAsync(daemon, "say notice"), Pre));
            EditFile("hooks/common/Hooks.csproj", ProjectFile(Garbled));
            Assert.StartsWith(string.Format(Broken, "common/speaks") + "the build of its C# library hooks/common/Hooks.csproj could not be loaded: ",
                Context(await AskAsync(daemon, "say notice"), Pre));
        }

        EditLibrary(Speaks.Replace("plugin says", "the edit says"));
        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskWithoutTheDaemonAsync("say notice"), Pre));
        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskWithoutTheDaemonAsync("say notice"), Pre));
        File.Delete(Path.Combine(TestDir, "hooks", "common", "Hooks.csproj"));

        Assert.Equal("NOTICE: plugin says notice on PreToolUse", Context(await AskWithoutTheDaemonAsync("say notice"), Pre));
    }

    [Fact]
    [Trait("Job", "contract: DYD-2519 item 6, the guard without its daemon skips a plugin with no good build with a notice, and builds none")]
    public async Task TheGuardWithoutItsDaemon_SkipsAPluginWithNoBuild_WithANotice()
    {
        await InitProjectAsync("none");
        WriteLibrary(Speaks);
        DeclarePlugin("speaks", "Fixture.Speaks");

        var context = Context(await AskWithoutTheDaemonAsync("say notice"), Pre);

        Assert.Equal("NOTICE: hook common/speaks has no build of its C# library hooks/common/Hooks.csproj yet, so the guard skipped it; the guard daemon builds it",
            context);
        Assert.False(Directory.Exists(Path.Combine(DydoDir, "_system", ".local", "hook-builds")), "the guard without its daemon started a build");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2519 item 6, where dynamic code is unsupported, as in the AOT dydo, a plugin is skipped with a notice that it needs the JIT daemon, and nothing is built or loaded")]
    public async Task WhereCodeCannotBeLoaded_APluginIsSkipped_WithANoticeThatItNeedsTheJitDaemon()
    {
        await InitProjectAsync("none");
        WriteLibrary(Speaks);
        DeclarePlugin("speaks", "Fixture.Speaks");

        var result = await GuardWithoutDynamicCodeAsync(Hook("Bash", new { command = "say notice" }), "--host", Claude);

        Assert.Equal("NOTICE: hook common/speaks is a C# plugin, which only the JIT guard daemon can load, so this dydo skipped it", Context(result, Pre));
        Assert.False(Directory.Exists(Path.Combine(DydoDir, "_system", ".local", "hook-builds")), "a dydo without dynamic code started a build");
    }

    private static async Task<CommandResult> AskWithPayloadAsync(GuardDaemonProcess daemon, string payload) =>
        Answer(await daemon.SendAsync(GuardCall.FromThisProcess(DydoVersion.Current, ["--host", Claude], payload)));

    // The JIT dydo with the runtime's switch for dynamic code off, as the AOT dydo has it, run as the host runs the guard.
    private async Task<CommandResult> GuardWithoutDynamicCodeAsync(string payload, params string[] args)
    {
        var config = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dydo.runtimeconfig.json")))!;
        var options = config["runtimeOptions"]!.AsObject();
        if (options["configProperties"] is not JsonObject properties)
            options["configProperties"] = properties = [];
        properties["System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported"] = false;
        var configPath = Path.Combine(HostScratch, "dydo.no-dynamic-code.runtimeconfig.json");
        await File.WriteAllTextAsync(configPath, config.ToJsonString());

        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = TestDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in (string[])["exec", "--runtimeconfig", configPath, GuardDaemonProcess.DllPath, "guard", .. args])
            start.ArgumentList.Add(argument);
        using var guard = Process.Start(start)!;
        var stdout = guard.StandardOutput.ReadToEndAsync();
        var stderr = guard.StandardError.ReadToEndAsync();
        await guard.StandardInput.WriteAsync(payload);
        guard.StandardInput.Close();
        await guard.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
        return new CommandResult(guard.ExitCode, await stdout, await stderr);
    }
}
