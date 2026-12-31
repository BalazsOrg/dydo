// Split from `dytest template xunit-tags` (DYTEST v0.2.0, Git blob 482c084a8b7b717a591e7aef993f3f846489d8aa):
// one declaration per file, its text unchanged. Change it only by re-running the template and splitting again.
namespace Dytest.TestTags;

/// <summary>Level: what the code would need for a higher-level test, and why that is not built.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UnitTestAttribute(string needs, string notBuilt) : Attribute
{
    public string Needs { get; } = needs;
    public string NotBuilt { get; } = notBuilt;
}
