// Split from `dytest template xunit-tags` (DYTEST v0.2.0, Git blob 482c084a8b7b717a591e7aef993f3f846489d8aa):
// one declaration per file, its text unchanged. Change it only by re-running the template and splitting again.
namespace Dytest.TestTags;

/// <summary>Job: holds current behaviour until the named condition.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PinAttribute(string reason, string until) : Attribute
{
    public string Reason { get; } = reason;
    public string Until { get; } = until;
}
