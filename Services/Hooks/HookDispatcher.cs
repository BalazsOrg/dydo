namespace DynaDocs.Services.Hooks;

/// <summary>
/// Runs, in order, every hook that handles a call, and merges their answers (DR 075 §5, §7): the strongest
/// severity wins and every message is shown. A broken hook is skipped with a notice. Warns refuse the call
/// together until its identical retry, as the guard's warn nudges do; a block refuses every attempt and
/// leaves the warn register as it was, so the warns behind it neither arm nor spend.
/// </summary>
public static class HookDispatcher
{
    public static HookVerdict Dispatch(HookPayload payload, IEnumerable<IHook> hooks, HookWarnRegister register)
    {
        var answers = new List<(string Hook, HookAnswer Answer)>();
        foreach (var hook in hooks)
        {
            if (Ask(hook, payload) is { } answer)
                answers.Add((hook.Name, answer));
        }

        // What a plugin's work left running did to the process since, undone before the dispatch decides.
        HookCall.Taken(payload)?.Restore();

        if (answers.Count == 0)
            return HookVerdict.Silent;

        var warns = answers.Where(answer => answer.Answer.Severity == HookSeverity.Warn).Select(answer => answer.Hook);
        HookSeverity? refusal = answers.Max(answer => answer.Answer.Severity) switch
        {
            HookSeverity.Block => HookSeverity.Block,
            HookSeverity.Warn => register.PassesOnRetry(warns, payload) ? null : HookSeverity.Warn,
            _ => null,
        };
        var shown = refusal == null ? answers.Where(answer => answer.Answer.Severity == HookSeverity.Notice) : answers;
        return new HookVerdict(refusal, [.. shown
            .OrderByDescending(answer => answer.Answer.Severity)
            .Select(answer => Line(answer.Answer.Severity, answer.Answer.Message))]);
    }

    /// <summary>A message as the agent reads it, led by its severity.</summary>
    public static string Line(HookSeverity severity, string message) => severity switch
    {
        HookSeverity.Block => "BLOCKED: " + message,
        HookSeverity.Warn => "WARNING: " + message,
        _ => "NOTICE: " + message,
    };

    private static HookAnswer? Ask(IHook hook, HookPayload payload)
    {
        try
        {
            return hook.Declaration.Handles(payload) ? hook.Answer(payload) : null;
        }
        catch (Exception ex)
        {
            return new HookAnswer(HookSeverity.Notice,
                $"hook {hook.Name} is broken, so the guard skipped it: {ex.GetBaseException().Message}");
        }
    }
}
