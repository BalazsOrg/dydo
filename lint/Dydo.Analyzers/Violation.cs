using System.Collections.Immutable;

namespace Dydo.Analyzers;

internal sealed class Violation
{
    internal static readonly Violation NotAForm = new("form", "This comment is not an allowed form");

    internal static readonly Violation NoReason = new(
        "reason",
        "This tool directive needs a one-line reason after its separator (' -- ', or '//' after a #pragma warning), with at least one word");

    internal static readonly Violation OffSurface = new(
        "surface",
        "This doc comment is off the published surface: an externally visible member of a project with IsPackable=true or a PackageId");

    private Violation(string reason, string fragment)
    {
        Reason = reason;
        Fragment = fragment;
        Properties = ImmutableDictionary<string, string?>.Empty.Add(CommentFormAnalyzer.ReasonKey, reason);
    }

    internal string Reason { get; }

    internal string Fragment { get; }

    internal ImmutableDictionary<string, string?> Properties { get; }

    internal static Violation SummaryLines() =>
        new("summary-lines", "This doc comment's summary runs past 2 lines");

    internal static Violation TagLines(string tag) =>
        new("tag-lines", $"This doc comment's <{tag}> runs past one line");

    internal static Violation Tag(string tag) =>
        new("tag", $"This doc comment carries <{tag}>, and a doc comment holds only <summary>, <param>, <returns> and <exception>");

    internal static Violation Content(string reason, string what, string quote) =>
        new(reason, $"This comment holds {what} ('{quote}')");
}
