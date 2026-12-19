// dytest's xUnit test metadata, printed by `dytest template xunit-tags`. Add it to the test project, for example as
// tests/DytestTags.cs, and mark each test:
//
//   [Fact, Feature("calc"), IntegrationTest(typeof(Calc)), Contract("add sums two numbers")]
//
// dytest reads these attributes from the C# source by their short names, so their namespace is the project's choice.
// Feature names a registry id, as a string literal or a constant. Each suite test carries one level and at least one job.
namespace Dytest.TestTags;

/// <summary>Owner: the feature this test belongs to; repeat it for a test with several owners.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class FeatureAttribute(string owner) : Attribute
{
    public string Owner { get; } = owner;
}

/// <summary>Level: calls the product the way a user does.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class EndToEndTestAttribute : Attribute;

/// <summary>Level: calls one module through its public entry point.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class IntegrationTestAttribute(Type entryPoint) : Attribute
{
    public Type EntryPoint { get; } = entryPoint;
}

/// <summary>Level: what the code would need for a higher-level test, and why that is not built.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UnitTestAttribute(string needs, string notBuilt) : Attribute
{
    public string Needs { get; } = needs;
    public string NotBuilt { get; } = notBuilt;
}

/// <summary>Job: the real bug or pitfall this test guards.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TrapAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}

/// <summary>Job: the spec or decision this test holds.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ContractAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}

/// <summary>Job: the crash, race or platform condition this test reaches.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class EdgeAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}

/// <summary>Job: holds current behaviour until the named condition.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PinAttribute(string reason, string until) : Attribute
{
    public string Reason { get; } = reason;
    public string Until { get; } = until;
}
