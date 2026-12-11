namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// A guard case with project hooks (DR 075 §5 to §7): POSIX shell scripts, each declared beside itself in
/// <c>hooks/&lt;folder&gt;/&lt;name&gt;.hook.json</c>, met through the guard's hook entry as each host's
/// installed hook calls it. Claude Code's carries <c>--host claude</c>; Codex's carries none, and its
/// payload a turn_id. A PostToolUse call carries <c>--post-write</c>, as dydo init wires it. Every case
/// that declares a hook is skipped on Windows, which runs no sh.
/// </summary>
public abstract class GuardHookDispatchCaseBase : GuardHookCaseBase
{
    protected const string Claude = "claude";
    protected const string Codex = "codex";
    protected const string Pre = "PreToolUse";
    protected const string Post = "PostToolUse";
    protected const string WarnRetryHint = "  (Retry the same call to proceed anyway.)";

    /// <summary>Declares <c>hooks/&lt;folder&gt;/&lt;name&gt;</c>, running <paramref name="script"/> under sh.</summary>
    protected void DeclareHook(string name, string script, string events = Pre, string? host = null,
        string? matcher = null, double? timeout = null, string folder = "common")
    {
        Skip.If(OperatingSystem.IsWindows(), "the test hooks are POSIX sh scripts");
        WriteFile($"hooks/{folder}/{name}.sh", "#!/bin/sh\n" + script + "\n");
        var declaration = new JsonObject
        {
            ["run"] = new JsonArray("sh", $"{name}.sh"),
            ["events"] = new JsonArray([.. events.Split(',').Select(name => (JsonNode)name)]),
        };
        if (host != null) declaration["host"] = host;
        if (matcher != null) declaration["matcher"] = matcher;
        if (timeout != null) declaration["timeout"] = timeout;
        WriteFile($"hooks/{folder}/{name}.hook.json", declaration.ToJsonString());
    }

    /// <summary>A script answering one <c>{severity, message}</c>; the message holds no single quote.</summary>
    protected static string Answering(string severity, string message) =>
        $"printf '%s' '{{\"severity\":\"{severity}\",\"message\":\"{message}\"}}'";

    /// <summary>A script that leaves <paramref name="file"/> in its own folder when it runs, and says nothing.</summary>
    protected static string Leaving(string file) => $"touch \"$(dirname \"$0\")/{file}\"";

    /// <summary>The path of a file a hook in <paramref name="folder"/> left.</summary>
    protected string LeftBy(string file, string folder = "common") => Path.Combine(TestDir, "hooks", folder, file);

    /// <summary>A shell call, made as <paramref name="host"/>'s installed hook makes it, on <paramref name="hookEvent"/>.</summary>
    protected Task<CommandResult> CallAsync(string host, string hookEvent = Pre, string command = "echo hi", string session = TestSessionId) =>
        SendAsync(Hook("Bash", new { command }, codex: host == Codex, sessionId: session, hookEvent: hookEvent), host, hookEvent);

    /// <summary><paramref name="payload"/>, sent with the argv <paramref name="host"/>'s installed hook carries on <paramref name="hookEvent"/>.</summary>
    protected Task<CommandResult> SendAsync(string payload, string host, string hookEvent = Pre)
    {
        string[] marker = host == Claude ? ["--host", Claude] : [];
        string[] lane = hookEvent == Post ? ["--post-write"] : [];
        return GuardWithStdinAsync(payload, [.. marker, .. lane]);
    }

    /// <summary>
    /// The additionalContext of the one <paramref name="hookEvent"/> object on stdout, carrying no
    /// decision; null when stdout is empty, as on a call nothing spoke on.
    /// </summary>
    protected static string? Context(CommandResult result, string hookEvent)
    {
        Assert.True(result.ExitCode == 0, $"exit {result.ExitCode}, expected 0.\nStderr: {result.Stderr}");
        if (result.Stdout.Length == 0)
            return null;
        using var json = JsonDocument.Parse(result.Stdout.Trim());
        var output = json.RootElement.GetProperty("hookSpecificOutput");
        Assert.Equal(["additionalContext", "hookEventName"], output.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal(hookEvent, output.GetProperty("hookEventName").GetString());
        return output.GetProperty("additionalContext").GetString();
    }

    /// <summary>
    /// Takes every permission off <paramref name="folder"/> for <paramref name="act"/>, then gives the owner's
    /// back. A user who lists the folder anyway, such as root, skips the case.
    /// </summary>
    protected static async Task WithFolderUnlistable(string folder, Func<Task> act)
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("the folder is closed by its POSIX mode");
        File.SetUnixFileMode(folder, UnixFileMode.None);
        try
        {
            Skip.If(CanList(folder), "this user lists a folder whatever its mode");
            await act();
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static bool CanList(string folder)
    {
        try
        {
            Directory.GetFiles(folder);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
