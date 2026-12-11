namespace Dydo.Analyzers;

internal sealed class DocElement
{
    internal DocElement(string name, int start, int innerStart, int innerEnd, int end)
    {
        Name = name;
        Start = start;
        InnerStart = innerStart;
        InnerEnd = innerEnd;
        End = end;
    }

    internal string Name { get; }

    internal int Start { get; }

    internal int InnerStart { get; }

    internal int InnerEnd { get; }

    internal int End { get; }
}
