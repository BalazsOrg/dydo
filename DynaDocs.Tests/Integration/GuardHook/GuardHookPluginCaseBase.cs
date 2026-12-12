namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using System.Xml.Linq;
using DynaDocs.Services.GuardClient;
using DynaDocs.Utils;

/// <summary>
/// A guard case with a project's C# hooks (DR 075 §8, DYD-2519): a class library in <c>hooks/&lt;folder&gt;/</c>, built
/// with the real .NET SDK from the sources the case writes, and hooks declared beside it by <c>plugin</c>. Only the guard
/// daemon builds, so a case meets a real daemon of its own, started here, whichever seam the run sends other guard calls
/// through; a case of the guard without its daemon calls the guard in this process. The library's restore has no
/// package source, so no build reaches the network: it reads the packages this machine already holds, from the folder
/// they are in before the case swaps the homes.
/// </summary>
public abstract class GuardHookPluginCaseBase : GuardHookDispatchCaseBase
{
    private readonly string _packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

    /// <summary>A budget long enough for a cold build on a loaded machine, and inside the daemon's 60 s stuck budget.</summary>
    protected const double BuildBudget = 45;

    /// <summary>
    /// A hook class that answers <c>say &lt;severity&gt;</c> with that severity, <c>where</c> with a notice naming its
    /// working directory and the call's <c>DYDO_PLUGIN_PROBE</c>, and anything else with nothing. It prints on both of
    /// its console streams first, as a debugging author would.
    /// </summary>
    protected const string Speaks = """
        namespace Fixture;

        using System.Text.Json;

        public sealed class Speaks
        {
            public string? Answer(string payload)
            {
                Console.WriteLine("plugin debug on stdout");
                Console.Error.WriteLine("plugin debug on stderr");
                var call = JsonDocument.Parse(payload).RootElement;
                var command = call.GetProperty("command").GetString();
                var hookEvent = call.GetProperty("event").GetString();
                if (command == "where")
                    return Say("notice", $"{hookEvent} in {Environment.CurrentDirectory} for {Environment.GetEnvironmentVariable("DYDO_PLUGIN_PROBE")}");
                return command is "say block" or "say warn" or "say notice" ? Say(command[4..], $"plugin says {command[4..]} on {hookEvent}") : null;
            }

            private static string Say(string severity, string message) =>
                JsonSerializer.Serialize(new Dictionary<string, string> { ["severity"] = severity, ["message"] = message });
        }
        """;

    protected static string TargetFramework => $"net{Environment.Version.Major}.0";

    /// <summary>The library in <c>hooks/&lt;folder&gt;/</c>: its project, with <paramref name="project"/> added to it, and <paramref name="code"/>.</summary>
    protected void WriteLibrary(string code, string folder = "common", string project = "")
    {
        WriteFile($"hooks/{folder}/Hooks.csproj", ProjectFile(project));
        WriteFile($"hooks/{folder}/nuget.config", new XElement("configuration",
            new XElement("packageSources", new XElement("clear")),
            new XElement("config", new XElement("add", new XAttribute("key", "globalPackagesFolder"), new XAttribute("value", _packages)))).ToString());
        WriteFile($"hooks/{folder}/Hooks.cs", code);
    }

    /// <summary>A class library's project file for this runtime, with <paramref name="project"/> added to it.</summary>
    protected static string ProjectFile(string project = "") => $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>{TargetFramework}</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
          </PropertyGroup>
        {project}
        </Project>
        """;

    /// <summary>An edit of the library's code: written after every build so far, so its last write is newer than theirs.</summary>
    protected void EditLibrary(string code, string folder = "common") => EditFile($"hooks/{folder}/Hooks.cs", code);

    /// <summary>An edit of a file the project already holds, its last write newer than before.</summary>
    protected void EditFile(string relativePath, string content)
    {
        var path = Path.Combine(TestDir, relativePath);
        var before = File.GetLastWriteTimeUtc(path);
        File.WriteAllText(path, content);
        File.SetLastWriteTimeUtc(path, before.AddSeconds(2) > DateTime.UtcNow ? before.AddSeconds(2) : DateTime.UtcNow);
    }

    /// <summary>Sets <c>DYDO_PLUGIN_PROBE</c> in the environment the guard calls carry, until disposed.</summary>
    protected static IDisposable WithProbe(string value) => WithVariable("DYDO_PLUGIN_PROBE", value);

    /// <summary>Sets <paramref name="name"/> in the environment the guard calls carry, and this process's, until disposed.</summary>
    protected static IDisposable WithVariable(string name, string value) => new Variable(name, value);

    /// <summary>Declares <c>hooks/&lt;folder&gt;/&lt;name&gt;</c>, run by the class <paramref name="entry"/> of the folder's library.</summary>
    protected void DeclarePlugin(string name, string entry, string events = Pre, double timeout = BuildBudget, string folder = "common")
    {
        var declaration = new JsonObject
        {
            ["plugin"] = entry,
            ["events"] = new JsonArray([.. events.Split(',').Select(name => (JsonNode)name)]),
            ["timeout"] = timeout,
        };
        WriteFile($"hooks/{folder}/{name}.hook.json", declaration.ToJsonString());
    }

    protected static GuardDaemonProcess StartDaemon(params string[] options) => GuardDaemonProcess.StartServingAsTheTool(FixtureRoot.Path, options);

    /// <summary>A shell call, made as Claude Code's installed hook makes it on <paramref name="hookEvent"/>, sent to <paramref name="daemon"/>.</summary>
    protected static async Task<GuardReply> SendAsync(GuardDaemonProcess daemon, string command, string hookEvent = Pre, string? cwd = null)
    {
        string[] argv = ["--host", Claude, .. hookEvent == Post ? ["--post-write"] : Array.Empty<string>()];
        var payload = Hook("Bash", new { command }, cwd: cwd, hookEvent: hookEvent);
        var reply = await daemon.SendAsync(GuardCall.FromThisProcess(DydoVersion.Current, argv, payload));
        Assert.True(reply.Status == GuardReplyStatus.Answered, $"The guard daemon answered {reply.Status}: {reply.Stderr}\n{daemon.Log}");
        return reply;
    }

    /// <summary>The same call's answer, as the host reads it.</summary>
    protected static async Task<CommandResult> AskAsync(GuardDaemonProcess daemon, string command, string hookEvent = Pre, string? cwd = null) =>
        Answer(await SendAsync(daemon, command, hookEvent, cwd));

    protected static CommandResult Answer(GuardReply reply) => new(reply.ExitCode, reply.Stdout, reply.Stderr);

    /// <summary>The same call answered by the guard in this process, as a plain <c>dydo guard</c> and the client's fallback answer it.</summary>
    protected Task<CommandResult> AskWithoutTheDaemonAsync(string command) =>
        GuardInProcessAsync(Hook("Bash", new { command }), "--host", Claude);

    private sealed class Variable : IDisposable
    {
        private readonly string _name;
        private readonly string? _before;

        public Variable(string name, string value)
        {
            _name = name;
            _before = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public void Dispose() => Environment.SetEnvironmentVariable(_name, _before);
    }
}
