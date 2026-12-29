namespace DynaDocs.Tests.EndToEnd;

/// <summary>
/// Shares one fixture, the built CLI, between all E2E classes. Parallelism is controlled
/// assembly-wide via AssemblyInfo.cs (DisableTestParallelization).
/// </summary>
[CollectionDefinition("EndToEnd")]
public class EndToEndCollection : ICollectionFixture<EndToEndFixture> { }
