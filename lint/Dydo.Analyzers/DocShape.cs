using System.Collections.Generic;
using System.Linq;

namespace Dydo.Analyzers;

internal static class DocShape
{
    private const string Summary = "summary";

    private static readonly HashSet<string> OneLineTags = new() { "param", "returns", "exception" };

    private static readonly HashSet<string> InlineTags = new() { "see", "paramref", "typeparamref", "c" };

    internal static Violation? Check(string body)
    {
        var summaryLines = new HashSet<int>();
        var cursor = 0;
        foreach (var element in DocElements.TopLevel(body))
        {
            if (Disallowed(element) is { } tag)
            {
                return Violation.Tag(tag);
            }

            if (InlineTags.Contains(element.Name))
            {
                continue;
            }

            summaryLines.UnionWith(ContentLines(body, cursor, element.Start));
            cursor = element.End;
            var inner = ContentLines(body, element.InnerStart, element.InnerEnd);
            if (element.Name == Summary)
            {
                summaryLines.UnionWith(inner);
            }
            else if (inner.Distinct().Count() > 1)
            {
                return Violation.TagLines(element.Name);
            }
        }

        summaryLines.UnionWith(ContentLines(body, cursor, body.Length));
        return summaryLines.Count > 2 ? Violation.SummaryLines() : null;
    }

    private static string? Disallowed(DocElement element) =>
        element.Name == Summary || OneLineTags.Contains(element.Name) || InlineTags.Contains(element.Name)
            ? element.Nested.FirstOrDefault(name => !InlineTags.Contains(name))
            : element.Name;

    private static IEnumerable<int> ContentLines(string body, int from, int to)
    {
        var line = 0;
        for (var index = 0; index < to; index++)
        {
            if (body[index] == '\n')
            {
                line++;
            }
            else if (index >= from && !char.IsWhiteSpace(body[index]))
            {
                yield return line;
            }
        }
    }
}
