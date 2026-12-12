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

    public HookAnswer? Answer(HookPayload payload) => Run(hook.Declaration, () => hook.Answer(payload));

    /// <summary>
    /// <paramref name="answer"/>, run on a worker and awaited for at most <paramref name="declaration"/>'s budget.
    /// <paramref name="abandoning"/> runs when the guard stops waiting, before the hook's failure is thrown.
    /// </summary>
    public static HookAnswer? Run(HookDeclaration declaration, Func<HookAnswer?> answer, Action? abandoning = null)
    {
        var budget = declaration.Budget;
        if (budget <= TimeSpan.Zero || budget > HookDeclaration.MaxBudget)
            throw new HookFailedException($"its budget, {declaration.BudgetSeconds} s, is not a positive time a wait can hold");

        var answering = Task.Run(answer);
        if (answering.Wait(budget))
            return answering.Result;

        AbandonedHookWork.Add(answering);
        abandoning?.Invoke();
        throw new HookFailedException($"it ran past its {declaration.BudgetSeconds} s budget, so the guard stopped waiting for it");
    }
}
