using System.Xml.Linq;

namespace Dydo.Analyzers.Tests;

internal sealed class BuildProperties
{
    private static readonly IReadOnlyDictionary<string, string> CapturedBy = ReadShippedTargets();

    private BuildProperties(IReadOnlyDictionary<string, string> values)
    {
        Values = values;
    }

    internal static BuildProperties Packable { get; } = With(isPackable: "true", packageId: null);

    internal static BuildProperties Unpublished { get; } = new(new Dictionary<string, string>());

    internal IReadOnlyDictionary<string, string> Values { get; }

    internal static BuildProperties With(string? isPackable, string? packageId)
    {
        var values = new Dictionary<string, string>();
        Add(values, "IsPackable", isPackable);
        Add(values, "PackageId", packageId);
        return new BuildProperties(values);
    }

    private static void Add(Dictionary<string, string> values, string msbuildProperty, string? value)
    {
        if (value is not null)
        {
            values[$"build_property.{CapturedBy[msbuildProperty]}"] = value;
        }
    }

    private static Dictionary<string, string> ReadShippedTargets()
    {
        var targets = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Dydo.Analyzers.targets"));
        var capture = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Dydo.Analyzers.PublishedSurface.targets"));
        var visible = targets.Descendants("CompilerVisibleProperty").Select(item => (string)item.Attribute("Include")!).ToHashSet();
        return capture.Descendants("PropertyGroup").Elements()
            .Where(property => visible.Contains(property.Name.LocalName))
            .ToDictionary(property => property.Value.Trim().TrimStart('$', '(').TrimEnd(')'), property => property.Name.LocalName);
    }
}
