namespace DynaDocs.Commands;

using DynaDocs.Services;
using DynaDocs.Services.Hooks;
using DynaDocs.Services.Hooks.Plugins;
using DynaDocs.Utils;

/// <summary>
/// The guard's hook dispatch (DR 075 §5 to §7), in the guard's one entry, so the daemon and a plain
/// <c>dydo guard</c> answer alike. A PreToolUse call meets the hooks only once the safety layers have
/// allowed it: their refusal is final. Each host reads the merged answer through the guard's own writers.
/// A refusal is the PreToolUse deny decision (GuardCommand.Refusal.cs), and anything else the hooks say is
/// additionalContext. A PostToolUse call has already run, so nothing refuses it: every message it draws
/// is additionalContext, in the post-write lane's one object (GuardCommand.SkillComments.cs).
/// </summary>
public static partial class GuardCommand
{
    private const string WarnRetryHint = "  (Retry the same call to proceed anyway.)";

    private static int Execute(string? cliAction, string? cliPath, string? cliCommand, string? host, IReadOnlyList<IHook> hooks)
    {
        // Everything the call writes to stderr is held, so a PreToolUse refusal can carry the
        // whole text as its deny reason, then replayed to stderr unchanged.
        var stderr = Console.Error;
        var transcript = new StringWriter();
        Console.SetError(transcript);
        GuardContext ctx;
        int exitCode;
        try
        {
            ctx = ParseInput(cliAction, cliPath, cliCommand, host);
            // A PostToolUse payload reaching a hook without --post-write still never blocks.
            var parsed = ctx;
            exitCode = IsPostToolUseHook(ctx) ? AfterWrite(() => parsed, hooks) : Evaluate(ctx);
            if (exitCode == ExitCodes.Success && IsPreToolUseHook(ctx))
                exitCode = AnswerPreToolUseHooks(ctx, hooks);
        }
        finally
        {
            // Gated once a C# plugin has run (PluginConsole), so work it left running writes nothing into the answer.
            Console.SetError(PluginConsole.Guard(stderr));
            stderr.Write(transcript.ToString());
        }

        return Conclude(ctx, exitCode, transcript.ToString());
    }

    private static int AnswerPreToolUseHooks(GuardContext ctx, IReadOnlyList<IHook> hooks)
    {
        var verdict = DispatchHooks(ctx, HookEvent.PreToolUse, hooks);
        foreach (var line in verdict.Lines)
            Console.Error.WriteLine(line);
        if (verdict.Refusal == HookSeverity.Warn)
            Console.Error.WriteLine(WarnRetryHint);
        if (verdict.Refusal != null)
            return ExitCodes.ToolError;
        if (verdict.Lines.Count > 0)
            AddHookContext("PreToolUse", string.Join("\n", verdict.Lines));
        return ExitCodes.Success;
    }

    /// <summary>What the PostToolUse hooks said, for the post-write lane's additionalContext; null when none spoke.</summary>
    private static string? PostToolUseHookNotice(GuardContext ctx, IReadOnlyList<IHook> hooks)
    {
        var lines = DispatchHooks(ctx, HookEvent.PostToolUse, hooks).Lines;
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    // A call with no payload has no session to key a warn on, and no event a hook could handle. Compiled
    // hooks run in this process, so each is held to its budget here; a process or C# plugin hook holds itself to its own.
    private static HookVerdict DispatchHooks(GuardContext ctx, HookEvent hookEvent, IReadOnlyList<IHook> compiled)
    {
        if (ctx.HasCliArgs || string.IsNullOrEmpty(ctx.SessionId))
            return HookVerdict.Silent;
        try
        {
            var projectRoot = ProjectRootOf();
            IReadOnlyList<IHook> hooks =
                [.. compiled.Select(hook => new BoundedHook(hook)), .. projectRoot == null ? [] : ProjectHooks.Find(projectRoot)];
            return hooks.Count == 0
                ? HookVerdict.Silent
                : HookDispatcher.Dispatch(PayloadOf(ctx, hookEvent, projectRoot), hooks,
                    new HookWarnRegister(() => GuardEnv.Load().MarkerDir));
        }
        catch (Exception ex)
        {
            return HookVerdict.Notice($"dydo could not run the hooks, so it skipped them: {ex.Message}");
        }
    }

    // The project the guard's own rules came from: the nearest dydo.json above the working directory,
    // none when that directory is gone.
    private static string? ProjectRootOf()
    {
        try
        {
            return new ConfigService().GetProjectRoot();
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static HookPayload PayloadOf(GuardContext ctx, HookEvent hookEvent, string? projectRoot)
    {
        var cwd = ExecutionDirectory(ctx);
        string?[] named = [ctx.FilePath, ctx.SearchPath, .. ctx.WriteTargets.Select(target => target.Path)];
        var paths = named.OfType<string>().Where(path => path.Length > 0)
            .Select(path => Path.GetFullPath(path, cwd)).Distinct().ToList();
        var shell = ctx.ToolName != null && ShellTools.Contains(ctx.ToolName);
        return new HookPayload(hookEvent, HostOf(ctx), ctx.SessionId!, ctx.ToolName, ActionOf(ctx.ToolName), paths,
            shell ? ctx.BashCommand : null, cwd, projectRoot, ToolInputOf(ctx.Payload));
    }

    private static HookHost? HostOf(GuardContext ctx) => (ctx.Host == ClaudeHost, ctx.FromCodex) switch
    {
        (true, _) => HookHost.Claude,
        (_, true) => HookHost.Codex,
        _ => null,
    };

    // The payload's action for each tool the hosts send, both hosts' names; any other tool has none.
    private static string? ActionOf(string? tool) => tool switch
    {
        null => null,
        _ when ShellTools.Contains(tool) => "execute",
        "write" => "write",
        "edit" or "multiedit" or "notebookedit" or "apply_patch" => "edit",
        "read" or "glob" or "grep" => "read",
        _ => null,
    };
}
