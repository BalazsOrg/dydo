using System.Collections.Generic;

namespace Dydo.Analyzers;

internal sealed class DocElement
{
    internal DocElement(string name, int start, int innerStart, int innerEnd, int end, IReadOnlyList<string> nested)
    {
        Name = name;
        Start = start;
        InnerStart = innerStart;
        InnerEnd = innerEnd;
        End = end;
        Nested = nested;
    }

    internal string Name { get; }

    internal int Start { get; }

    internal int InnerStart { get; }

    internal int InnerEnd { get; }

    internal int End { get; }

    internal IReadOnlyList<string> Nested { get; }
}
