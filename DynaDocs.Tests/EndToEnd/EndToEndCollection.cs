namespace DynaDocs.Tests.EndToEnd;

/// <summary>
/// Shares one fixture so the CLI builds once for all E2E classes. Parallelism is controlled
/// assembly-wide via AssemblyInfo.cs (DisableTestParallelization).
/// </summary>
[CollectionDefinition("EndToEnd")]
public class EndToEndCollection : ICollectionFixture<EndToEndFixture> { }
