// Split from `dytest template xunit-tags` (DYTEST v0.2.0, Git blob 482c084a8b7b717a591e7aef993f3f846489d8aa):
// one declaration per file, its text unchanged. Change it only by re-running the template and splitting again.
namespace Dytest.TestTags;

/// <summary>Level: calls one module through its public entry point.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class IntegrationTestAttribute(Type entryPoint) : Attribute
{
    public Type EntryPoint { get; } = entryPoint;
}
