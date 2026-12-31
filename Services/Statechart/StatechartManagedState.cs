namespace DynaDocs.Services.Statechart;

internal sealed record StatechartManagedState(StatechartDependencies Dependencies, string[] Stale, string[] Damaged);
