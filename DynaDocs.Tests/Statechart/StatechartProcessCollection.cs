namespace DynaDocs.Tests.Statechart;

using DynaDocs.Tests.EndToEnd;

/// <summary>
/// Rows that change this process's environment or relaunch dydo from it run alone: the flow's resolver
/// reads this process's <c>PATH</c>, <c>JAVA</c> and <c>TLA2TOOLS</c>, and an owner a lifetime starts
/// inherits its XDG homes.
/// </summary>
[CollectionDefinition("StatechartProcess", DisableParallelization = true)]
public sealed class StatechartProcessCollection : ICollectionFixture<EndToEndFixture>;
