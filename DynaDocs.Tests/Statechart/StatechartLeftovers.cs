namespace DynaDocs.Tests.Statechart;

internal static class StatechartLeftovers
{
    public static string[] Left(string root) => Directory.Exists(root)
        ? Directory.GetDirectories(root).Where(directory => Path.GetFileName(directory) != "requests").ToArray()
        : [];
}
