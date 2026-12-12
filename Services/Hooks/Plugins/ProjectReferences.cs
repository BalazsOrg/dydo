namespace DynaDocs.Services.Hooks.Plugins;

using System.Collections.Concurrent;
using System.Xml;
using System.Xml.Linq;

/// <summary>
/// The projects a project file references directly through <c>ProjectReference</c>, as full paths, read from the file
/// itself and kept until the file changes. A reference spelled with an MSBuild property or a wildcard is not read; a file
/// that cannot be read references nothing, and its build says why.
/// </summary>
internal static class ProjectReferences
{
    private static readonly ConcurrentDictionary<string, (DateTime Written, long Length, string[] References)> Read = new();

    public static IReadOnlyList<string> Of(string project)
    {
        var file = new FileInfo(project);
        if (!file.Exists)
            return [];
        if (Read.TryGetValue(project, out var known) && known.Written == file.LastWriteTimeUtc && known.Length == file.Length)
            return known.References;

        var references = Parse(project);
        Read[project] = (file.LastWriteTimeUtc, file.Length, references);
        return references;
    }

    private static string[] Parse(string project)
    {
        var directory = Path.GetDirectoryName(project)!;
        try
        {
            return [.. XDocument.Load(project).Descendants()
                .Where(element => element.Name.LocalName == "ProjectReference")
                .Select(element => (string?)element.Attribute("Include"))
                .OfType<string>()
                .SelectMany(include => include.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Where(include => !include.Contains("$(", StringComparison.Ordinal) && !include.Contains('*'))
                .Select(include => Path.GetFullPath(Path.Combine(directory, include.Replace('\\', Path.DirectorySeparatorChar))))];
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
