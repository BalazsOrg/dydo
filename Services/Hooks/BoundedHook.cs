namespace DynaDocs.Services.Hooks;

/// <summary>
/// A hook that runs in dydo's own process, compiled in or a project's C# plugin, held to its budget
/// (DR 075 §7). Its answer is awaited on a worker for at most the budget. Past it the guard stops waiting,
/// and the hook is broken; nothing can stop its work, so that becomes <see cref="AbandonedHookWork"/>.
/// </summary>
public sealed class BoundedHook(IHook hook) : IHook
{
    public string Name => hook.Name;

    public HookDeclaration Declaration => hook.Declaration;

    public HookAnswer? Answer(HookPayload payload)
    {
        var budget = hook.Declaration.Budget;
        if (budget <= TimeSpan.Zero || budget > HookDeclaration.MaxBudget)
            throw new HookFailedException($"its budget, {hook.Declaration.BudgetSeconds} s, is not a positive time a wait can hold");

        var answering = Task.Run(() => hook.Answer(payload));
        if (answering.Wait(budget))
            return answering.Result;

        AbandonedHookWork.Add(answering);
        throw new HookFailedException($"it ran past its {hook.Declaration.BudgetSeconds} s budget, so the guard stopped waiting for it");
    }
}
